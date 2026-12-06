using System;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using MEPPanel.Infrastructure;

namespace MEPPanel.Services
{
    /// <summary>
    /// While a document is being opened, silently clicks away Revit dialogs and deletes warnings.
    /// This is what lets batch tools (Files Cleaner, Navis Exporter) open many models unattended.
    ///
    /// All handlers are subscribed once and only act while <c>_opening &gt; 0</c>.
    /// If an open fails or is cancelled Revit never raises DocumentOpened, so the first Idling event
    /// afterwards resets the guard - otherwise dialogs would stay suppressed for the whole session.
    /// </summary>
    internal static class OpenGuard
    {
        private static UIControlledApplication _app;
        private static int _opening;
        private static bool _idlingHooked;

        public static void Enable(UIControlledApplication app)
        {
            if (_app != null)
                return;

            _app = app;
            app.ControlledApplication.DocumentOpening += OnDocumentOpening;
            app.ControlledApplication.DocumentOpened += OnDocumentOpened;
            app.ControlledApplication.FailuresProcessing += OnFailuresProcessing;
            app.DialogBoxShowing += OnDialogBoxShowing;
        }

        public static void Disable()
        {
            if (_app == null)
                return;

            _app.ControlledApplication.DocumentOpening -= OnDocumentOpening;
            _app.ControlledApplication.DocumentOpened -= OnDocumentOpened;
            _app.ControlledApplication.FailuresProcessing -= OnFailuresProcessing;
            _app.DialogBoxShowing -= OnDialogBoxShowing;
            UnhookIdling();

            _opening = 0;
            _app = null;
        }

        private static void OnDocumentOpening(object sender, DocumentOpeningEventArgs e)
        {
            _opening++;
            HookIdling();
        }

        private static void OnDocumentOpened(object sender, DocumentOpenedEventArgs e)
        {
            if (_opening > 0)
                _opening--;

            if (_opening == 0)
                UnhookIdling();
        }

        private static void OnIdling(object sender, IdlingEventArgs e)
        {
            // Revit is idle, so nothing is being opened any more (covers failed / cancelled opens).
            _opening = 0;
            UnhookIdling();
        }

        private static void OnFailuresProcessing(object sender, FailuresProcessingEventArgs e)
        {
            if (_opening == 0)
                return;

            try
            {
                FailuresAccessor accessor = e.GetFailuresAccessor();
                bool deletedAny = false;

                foreach (FailureMessageAccessor failure in accessor.GetFailureMessages().ToList())
                {
                    // Only warnings can be deleted; deleting an error would throw.
                    if (failure.GetSeverity() != FailureSeverity.Warning)
                        continue;

                    accessor.DeleteWarning(failure);
                    deletedAny = true;
                }

                if (deletedAny)
                    e.SetProcessingResult(FailureProcessingResult.Continue);
            }
            catch (Exception ex)
            {
                Log.Error("OpenGuard: could not clear warnings", ex);
            }
        }

        private static void OnDialogBoxShowing(object sender, DialogBoxShowingEventArgs e)
        {
            if (_opening == 0)
                return;

            try
            {
                Log.Info("OpenGuard: dialog suppressed (" + e.DialogId + ")");
                e.OverrideResult(1); // IDOK
            }
            catch (Exception ex)
            {
                Log.Error("OpenGuard: could not suppress dialog", ex);
            }
        }

        private static void HookIdling()
        {
            if (_app == null || _idlingHooked)
                return;

            _app.Idling += OnIdling;
            _idlingHooked = true;
        }

        private static void UnhookIdling()
        {
            if (_app == null || !_idlingHooked)
                return;

            _app.Idling -= OnIdling;
            _idlingHooked = false;
        }
    }
}
