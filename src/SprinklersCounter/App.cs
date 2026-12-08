using System;
using System.Reflection;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using Kemet.Dc3D;
using SprinklersCounter.Dc3D;
using SprinklersCounter.Handlers;
using SprinklersCounter.Services;
using SprinklersCounter.UI;

namespace SprinklersCounter
{
    /// <summary>
    /// Start-with-Revit module of the Kemet MEP tab (the MEP Panel host starts it: one line in StartupModuleCatalog.cs, no .addin of its own).
    /// It exists because the direction arrows are drawn with DirectContext3D, which needs a server registered at startup and an Idling loop.
    /// The order of OnStartup is the order that works (see the revit-directcontext3d skill); OnShutdown does it in reverse.
    /// </summary>
    public class App : IExternalApplication
    {
        private const string ButtonName = "SprinklersCounter.Count";
        private const string ButtonText = "Count\nSprinklers";
        private const string ButtonCommandClass = "SprinklersCounter.Commands.SprinklersCounterCommand";
        private const string ButtonTooltip = "Pick a pipe of the fire protection network, then click one of the two arrows to count the sprinklers in that direction.";

        private SprinklerArrowsServer _server;

        /// <summary>Called by the host before OnStartup (found by reflection). Adds this module's button; never names a tab or panel.</summary>
        public void SetRibbonPanel(RibbonPanel panel)
        {
            var button = new PushButtonData(ButtonName, ButtonText, Assembly.GetExecutingAssembly().Location, ButtonCommandClass);
            button.ToolTip = ButtonTooltip;
            RibbonIcons.ApplyCount(button);
            panel.AddItem(button);
        }

        public Result OnStartup(UIControlledApplication application)
        {
            try
            {
                // the tools (the first active tool owns the mouse), then the server (added AND activated), then the events
                ExternalRequestHandler.Instance.Initialize();   // the modeless window posts its Revit work through this ExternalEvent
                Dc3DEngine.Register(SprinklerArrowsTool.Instance);
                Dc3DEngine.AddMouseBlocker(SprinklerCountWindowService.ContainsScreenPoint);   // no hover / click on arrows under the result window

                _server = new SprinklerArrowsServer();
                Dc3DRegistry.Register(_server);

                application.Idling += OnIdling;
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                // undo whatever was already started, so a half-started module leaves no hook, server or event behind
                try { StopAll(application); }
                catch (Exception cleanupEx) { System.Diagnostics.Debug.WriteLine("[Dc3D] Startup cleanup: " + cleanupEx); }

                TaskDialog.Show("Sprinklers counter", "Startup failed:\n" + ex);
                return Result.Failed;
            }
        }

        public Result OnShutdown(UIControlledApplication application)
        {
            StopAll(application);
            return Result.Succeeded;
        }

        /// <summary>
        /// Reverse order of startup: stop the events, then hooks and windows, then remove the server.
        /// Safe after a partial startup: every step ignores what was never started.
        /// </summary>
        private void StopAll(UIControlledApplication application)
        {
            application.Idling -= OnIdling;
            Dc3DEngine.Shutdown();
            Dc3DRegistry.Unregister(_server);
            _server = null;
            SprinklerCountWindowService.Close();
            ExternalRequestHandler.Instance.Shutdown();
        }

        private static void OnIdling(object sender, IdlingEventArgs e)
        {
            // an exception escaping an event handler is reported to the user by Revit: catch everything here
            try
            {
                Dc3DEngine.OnIdling(sender as UIApplication, e);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("[Dc3D] Idling: " + ex);
            }
        }
    }
}
