using System;
using Autodesk.Revit.UI;
using SprinklersCounter.Models;

namespace SprinklersCounter.Services
{
    /// <summary>
    /// Lets the modeless result window ask Revit to do something. A modeless window runs outside any Revit API context, so its buttons
    /// <see cref="Post"/> the work here and Revit runs it a moment later, in a valid API context (ExternalEvent).
    /// Only the last posted request is kept: a second click before Revit got to the first replaces it.
    /// </summary>
    internal sealed class ExternalRequestService : IExternalEventHandler
    {
        public static readonly ExternalRequestService Instance = new ExternalRequestService();

        private const string DialogTitle = "Sprinklers counter";

        private readonly object _sync = new object();
        private ExternalEvent _externalEvent;
        private Action<UIApplication> _pendingWork;

        private ExternalRequestService()
        {
        }

        /// <summary>Call once, from OnStartup (the event can only be created in a Revit API context).</summary>
        public void Initialize()
        {
            if (_externalEvent == null) _externalEvent = ExternalEvent.Create(this);
        }

        public void Shutdown()
        {
            if (_externalEvent == null) return;
            _externalEvent.Dispose();
            _externalEvent = null;
        }

        public void Post(Action<UIApplication> work)
        {
            if (_externalEvent == null) return;

            lock (_sync) { _pendingWork = work; }
            _externalEvent.Raise();
        }

        public void Execute(UIApplication application)
        {
            Action<UIApplication> work;
            lock (_sync)
            {
                work = _pendingWork;
                _pendingWork = null;
            }
            if (work == null) return;

            try
            {
                work(application);
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                // Esc in a pick: the user is done, nothing to report
            }
            catch (UserMessageException ex)
            {
                TaskDialog.Show(DialogTitle, ex.Message);
            }
            catch (Exception ex)
            {
                TaskDialog.Show(DialogTitle, ex.Message);
            }
        }

        public string GetName()
        {
            return "Sprinklers counter request";
        }
    }
}
