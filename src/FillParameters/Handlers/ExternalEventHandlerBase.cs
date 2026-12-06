using System;
using Autodesk.Revit.UI;

namespace FillParameters.Handlers
{
    /// <summary>
    /// Base class for the ExternalEvent handlers of a modeless window: the window hands over a request object,
    /// Revit calls the handler when it is ready for API calls, and <see cref="HandleRequest"/> runs in that context.
    /// Create instances only inside a command's Execute (ExternalEvent.Create needs a valid API context).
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
