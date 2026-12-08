using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Autodesk.Revit.UI;
using MEPPanel.Infrastructure;
using MEPPanel.Licensing;
using MEPPanel.Modules;
using MEPPanel.Ribbon;
using MEPPanel.Services;

namespace MEPPanel
{
    /// <summary>
    /// Host add-in: builds the "Kemet MEP" ribbon tab and wires every button to a stand-alone add-in DLL.
    /// It is the only project of the family that needs a .addin manifest; the other add-ins are plain DLLs
    /// (on-demand commands from <see cref="ButtonCatalog"/>, or start-with-Revit modules from <see cref="StartupModuleCatalog"/>).
    /// The button list lives in <see cref="ButtonCatalog"/>.
    /// </summary>
    public sealed class Plugin : IExternalApplication
    {
        internal const string TabName = "Kemet MEP";

        public Result OnStartup(UIControlledApplication application)
        {
            try
            {
                // startup checks for the whole tab, one line per check: comment a line out to switch that check off
                // (values are in Licensing\LicensePolicy.cs; the checks listed here run at the same time)
                LicenseResult license = LicenseGate.Run(new Task<LicenseResult>[]
                {
                    LicenseGate.CheckExpiry(),        // soft expiry date, from the internet
                    LicenseGate.CheckLicenseFile(),   // license file on the network share
                    LicenseGate.CheckDomain(),        // Windows domain of the current user
                });
                if (!license.IsAllowed)
                {
                    Log.Info("Startup blocked: " + license.Reason);
                    TaskDialog.Show(LicensePolicy.ProductName, license.Message);
                    return Result.Failed;
                }

                string revitVersion = application.ControlledApplication.VersionNumber; // "2023" ... "2026"
                IReadOnlyList<string> searchDirs = AddinLocator.GetSearchDirectories(revitVersion);

                Log.Info("MEP Panel starting in Revit " + revitVersion + ". DLL search: " + string.Join(" ; ", searchDirs));

                EnsureTab(application);
                Dictionary<PanelId, RibbonPanel> panels = EnsurePanels(application);

                bool needsOpenGuard = false;
                int added = 0;
                int skipped = 0;

                foreach (ButtonDef def in ButtonCatalog.All)
                {
                    try
                    {
                        if (AddButton(panels[def.Panel], def, searchDirs))
                        {
                            added++;
                            needsOpenGuard |= def.NeedsOpenGuard;
                        }
                        else
                        {
                            skipped++;
                        }
                    }
                    catch (Exception ex)
                    {
                        skipped++;
                        Log.Error("Could not add button '" + def.Name + "' (" + def.Text.Replace("\n", " ") + ")", ex);
                    }
                }

                if (needsOpenGuard)
                    OpenGuard.Enable(application);

                // after the ribbon tab exists: add-ins that start with Revit and add their buttons to it (own panel or a host panel)
                StartupModuleLoader.StartAll(application, searchDirs, title => EnsurePanel(application, title));

                Log.Info("MEP Panel ready: " + added + " button(s) added, " + skipped + " skipped (DLL not installed).");
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                Log.Error("MEP Panel failed to start", ex);
                TaskDialog.Show("MEP Panel", "MEP Panel could not create its ribbon tab:\n\n" + ex.Message);
                return Result.Failed;
            }
        }

        public Result OnShutdown(UIControlledApplication application)
        {
            StartupModuleLoader.ShutdownAll(application);
            OpenGuard.Disable();
            return Result.Succeeded;
        }

        private static void EnsureTab(UIControlledApplication application)
        {
            try
            {
                application.CreateRibbonTab(TabName);
            }
            catch (Exception ex)
            {
                // Revit throws when the tab already exists; the panels are then added to the existing tab.
                Log.Info("Ribbon tab '" + TabName + "' not created (" + ex.Message + ")");
            }
        }

        private static Dictionary<PanelId, RibbonPanel> EnsurePanels(UIControlledApplication application)
        {
            var panels = new Dictionary<PanelId, RibbonPanel>();

            foreach (PanelId id in Enum.GetValues(typeof(PanelId)))
                panels[id] = EnsurePanel(application, id.ToString());

            return panels;
        }

        /// <summary>Creates the panel in the Kemet MEP tab, or returns the existing one with that title.</summary>
        private static RibbonPanel EnsurePanel(UIControlledApplication application, string title)
        {
            try
            {
                return application.CreateRibbonPanel(TabName, title);
            }
            catch (Exception)
            {
                RibbonPanel existing = application.GetRibbonPanels(TabName).FirstOrDefault(p => p.Name == title);
                if (existing == null)
                    throw;
                return existing;
            }
        }

        /// <returns>true when something was added to the ribbon; false when the DLL is not installed.</returns>
        private static bool AddButton(RibbonPanel panel, ButtonDef def, IReadOnlyList<string> searchDirs)
        {
            if (def.IsPulldown)
                return AddPulldown(panel, def, searchDirs);

            PushButtonData data = CreatePushButtonData(def, searchDirs);
            if (data == null)
                return false;

            RibbonItem item = panel.AddItem(data);
            if (def.StartsDisabled)
                item.Enabled = false;

            if (def.SeparatorAfter)
                panel.AddSeparator();

            return true;
        }

        private static bool AddPulldown(RibbonPanel panel, ButtonDef def, IReadOnlyList<string> searchDirs)
        {
            var items = new List<PushButtonData>();
            foreach (ButtonDef child in def.Children)
            {
                PushButtonData childData = CreatePushButtonData(child, searchDirs);
                if (childData != null)
                    items.Add(childData);
            }

            if (items.Count == 0)
                return false;

            var pulldownData = new PulldownButtonData(def.Name, def.Text)
            {
                LargeImage = IconProvider.Get(def.Icon, def.Text),
                ToolTip = GetToolTip(def)
            };

            var pulldown = (PulldownButton)panel.AddItem(pulldownData);
            foreach (PushButtonData item in items)
                pulldown.AddPushButton(item);

            if (def.SeparatorAfter)
                panel.AddSeparator();

            return true;
        }

        private static PushButtonData CreatePushButtonData(ButtonDef def, IReadOnlyList<string> searchDirs)
        {
            string dllPath = AddinLocator.Find(def.Dll, searchDirs);
            if (dllPath == null)
            {
                Log.Info("Skipped '" + FlatText(def.Text) + "': " + def.Dll + " not found.");
                return null;
            }

            var data = new PushButtonData(def.Name, def.Text, dllPath, def.ClassName)
            {
                LargeImage = IconProvider.Get(def.Icon, def.Text),
                ToolTip = GetToolTip(def)
            };

            if (!string.IsNullOrEmpty(def.AvailabilityClass))
                data.AvailabilityClassName = def.AvailabilityClass;

            return data;
        }

        private static string GetToolTip(ButtonDef def)
        {
            return string.IsNullOrWhiteSpace(def.ToolTip) ? FlatText(def.Text) : def.ToolTip;
        }

        private static string FlatText(string text)
        {
            return text.Replace("\r", "").Replace("\n", " ");
        }
    }
}
