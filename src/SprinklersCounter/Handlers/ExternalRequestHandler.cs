using System;
using Autodesk.Revit.UI;
using KemetKit;
using SprinklersCounter.Services;

namespace SprinklersCounter.Handlers
{
    /// <summary>
    /// Lets the modeless result window ask Revit to do something: its buttons <see cref="Post"/> the work here and Revit runs it a moment
    /// later, in a valid API context (ExternalEvent). Only the last posted request is kept.
    /// One instance for the whole session (this add-in is a start-with-Revit module and its window is opened by the arrows tool,
    /// not by a command), created in OnStartup - the only difference from the per-window handlers of the other add-ins.
    /// </summary>
    internal sealed class ExternalRequestHandler : ExternalEventHandlerBase<Action<UIApplication>>
    {
        private static ExternalRequestHandler _instance;

        private ExternalRequestHandler()
        {
        }

        /// <summary>Call once, from OnStartup (the event can only be created in a Revit API context).</summary>
        public static void Initialize()
        {
            if (_instance == null) _instance = new ExternalRequestHandler();
        }

        public static void Shutdown()
        {
            if (_instance == null) return;
            _instance.Dispose();
            _instance = null;
        }

        /// <summary>Queues work for Revit; a message tells the user when Revit refused it.</summary>
        public static void Post(Action<UIApplication> work)
        {
            if (_instance == null) return;
            if (!_instance.TryRaise(work))
            {
                SprinklerCountWindowService.ShowError("Revit is busy. Finish the current command (Esc) and try again.");
            }
        }

        protected override void HandleRequest(UIApplication application, Action<UIApplication> work)
        {
            if (work == null) return;

            try
            {
                work(application);
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                // Esc in a pick: the user is done, nothing to report
            }
            catch (UserFacingException ex)
            {
                SprinklerCountWindowService.ShowError(ex.Message);
            }
            catch (Exception ex)
            {
                SprinklerCountWindowService.ShowError(ex.Message);
            }
        }
    }
}
