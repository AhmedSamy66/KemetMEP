using System;
using Autodesk.Revit.UI;

namespace KemetKit
{
    /// <summary>
    /// Base class of every ExternalEvent handler of the tab. A modeless window (or a tool) hands over a request object with
    /// <see cref="TryRaise"/>; Revit calls the handler when it is ready for API calls, and <see cref="HandleRequest"/> runs in that context.
    /// Only the last request is kept: a second one before Revit got to the first replaces it.
    /// Create instances only in a valid API context: inside a command's Execute or an application's OnStartup (ExternalEvent.Create).
    /// Linked as source from src\Shared\Kit into every add-in, like the design system: each DLL carries its own copy.
    /// </summary>
    internal abstract class ExternalEventHandlerBase<TRequest> : IExternalEventHandler, IDisposable
    {
        private readonly object _lock = new object();
        private readonly ExternalEvent _externalEvent;
        private TRequest _pendingRequest;

        protected ExternalEventHandlerBase()
        {
            _externalEvent = ExternalEvent.Create(this);
        }

        /// <summary>Queues the request; false when Revit refused the event (try again later).</summary>
        public bool TryRaise(TRequest request)
        {
            lock (_lock)
            {
                _pendingRequest = request;
            }

            ExternalEventRequest result = _externalEvent.Raise();
            return result == ExternalEventRequest.Accepted || result == ExternalEventRequest.Pending;
        }

        public void Execute(UIApplication application)
        {
            TRequest request;
            lock (_lock)
            {
                request = _pendingRequest;
                _pendingRequest = default(TRequest);
            }

            HandleRequest(application, request);
        }

        public string GetName()
        {
            return GetType().Name;
        }

        public void Dispose()
        {
            _externalEvent.Dispose();
        }

        protected abstract void HandleRequest(UIApplication application, TRequest request);
    }
}
