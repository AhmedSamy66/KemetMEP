using Autodesk.Revit.DB.ExternalService;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using MepWizard.Branch;
using MepWizard.Commands;
using MepWizard.Config;
using MepWizard.Core;
using MepWizard.Gizmo;
using MepWizard.UI;
using System;
using System.Reflection;

namespace MepWizard
{
    /// <summary>
    /// MEP Wizard: one add-in hosting the Branch and Gizmo tools, with one Mode and one Settings button.
    /// It has no .addin file of its own: the MEP Panel host loads this DLL when Revit starts, hands over the ribbon panel
    /// (SetRibbonPanel) and calls OnStartup / OnShutdown. Tab and panel names, and the license / expiry / domain checks,
    /// belong to the host (they run once before any add-in starts).
    /// </summary>
    public class App : IExternalApplication
    {
        internal static PushButton BranchButton, GizmoButton, SettingsButton;

        private ToolServerBase[] _servers;
        private RibbonPanel _panel;

        /// <summary>Called by the MEP Panel host before OnStartup: the panel that receives the Branch / Gizmo / Settings buttons.</summary>
        public void SetRibbonPanel(RibbonPanel panel)
        {
            _panel = panel;
        }

        public Result OnStartup(UIControlledApplication app)
        {
            try
            {
                if (_panel == null)
                    throw new InvalidOperationException("MEP Wizard must be started by the MEP Panel host: no ribbon panel was provided.");

                WizardConfig.Load();
                Theme.Rebuild();

                // priority order: the Branch gizmo (explicitly started) wins over the selection-driven Gizmo
                InteractionEngine.Register(BranchTool.Instance, GizmoTool.Instance);

                _servers = new ToolServerBase[] { new BranchServer(), new GizmoServer() };
                RegisterServers(_servers);

                BuildRibbon(_panel);

                app.SelectionChanged += OnSelectionChanged;
                app.Idling += OnIdling;
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                TaskDialog.Show("MEP Wizard", "Startup failed:\n" + ex);
                return Result.Failed;
            }
        }

        public Result OnShutdown(UIControlledApplication app)
        {
            app.SelectionChanged -= OnSelectionChanged;
            app.Idling -= OnIdling;
            InteractionEngine.Shutdown();
            UnregisterServers(_servers);
            return Result.Succeeded;
        }

        // ------------------------------------------------------------ events
        private static void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                GizmoTool.Instance.SetHandles(GizmoBuilder.Build(e.GetDocument(), e.GetSelectedElements()));
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("[MepWizard] SelectionChanged: " + ex.Message); }
        }

        private static void OnIdling(object sender, IdlingEventArgs e)
        {
            try { InteractionEngine.OnIdling(sender as UIApplication, e); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("[MepWizard] Idling: " + ex); }
        }

        /// <summary>Called by the settings window after Apply / OK so the new values show up immediately.</summary>
        internal static void OnSettingsChanged(UIApplication uiapp)
        {
            Theme.IsDark = Theme.Resolve(uiapp);
            Theme.Rebuild();
            GizmoTool.Instance.Rebuild(uiapp.ActiveUIDocument);   // new angle step / drain slope
            InteractionEngine.RequestRefresh();
        }

        // ------------------------------------------------------------ servers
        private static void RegisterServers(ToolServerBase[] servers)
        {
            var service = ExternalServiceRegistry.GetService(ExternalServices.BuiltInExternalServices.DirectContext3DService)
                          as MultiServerService;
            if (service == null) throw new InvalidOperationException("DirectContext3D service is not available.");

            foreach (ToolServerBase s in servers) service.AddServer(s);

            var active = service.GetActiveServerIds();
            foreach (ToolServerBase s in servers) active.Add(s.GetServerId());
            service.SetActiveServers(active);
        }

        private static void UnregisterServers(ToolServerBase[] servers)
        {
            if (servers == null) return;
            try
            {
                var service = ExternalServiceRegistry.GetService(ExternalServices.BuiltInExternalServices.DirectContext3DService)
                              as MultiServerService;
                if (service == null) return;
                foreach (ToolServerBase s in servers) service.RemoveServer(s.GetServerId());
            }
            catch { /* Revit is closing */ }
        }

        // ------------------------------------------------------------ ribbon
        private static void BuildRibbon(RibbonPanel panel)
        {
            string asm = Assembly.GetExecutingAssembly().Location;

            BranchButton = AddButton(panel, "MepWizardBranch", "Branch", asm, typeof(BranchCommand));
            GizmoButton = AddButton(panel, "MepWizardGizmo", "Gizmo", asm, typeof(GizmoToggleCommand));
            panel.AddSeparator();
            SettingsButton = AddButton(panel, "MepWizardSettings", "Settings", asm, typeof(SettingsCommand));

            RibbonIcons.ApplyBranch(BranchButton);
            RibbonIcons.ApplyGizmo(GizmoButton, GizmoTool.Instance.Enabled);
            RibbonIcons.ApplySettings(SettingsButton);
        }

        private static PushButton AddButton(RibbonPanel panel, string name, string text, string assemblyPath, Type command)
        {
            return panel.AddItem(new PushButtonData(name, text, assemblyPath, command.FullName)) as PushButton;
        }
    }
}
