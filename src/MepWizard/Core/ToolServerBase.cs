using System;
using System.Diagnostics;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.DirectContext3D;
using Autodesk.Revit.DB.ExternalService;

namespace MepWizard.Core
{
    /// <summary>
    /// Shared plumbing of the two DirectContext3D servers: registration data, "only draw when my tool is current",
    /// and keeping the previous frame's buffers alive until the next frame is drawn.
    /// </summary>
    internal abstract class ToolServerBase : IDirectContext3DServer
    {
        private DrawBatch _previous;

        protected abstract ToolBase Tool { get; }
        protected abstract Guid ServerId { get; }
        protected abstract string ServerName { get; }
        protected abstract string ServerVendor { get; }
        protected abstract string ServerDescription { get; }

        /// <summary>Builds this frame, or returns null to skip it.</summary>
        protected abstract DrawBatch BuildFrame(View view);

        public abstract Outline GetBoundingBox(View view);

        // ------------------------------------------------------------ IExternalServer
        public Guid GetServerId() { return ServerId; }
        public ExternalServiceId GetServiceId() { return ExternalServices.BuiltInExternalServices.DirectContext3DService; }
        public string GetName() { return ServerName; }
        public string GetVendorId() { return ServerVendor; }
        public string GetDescription() { return ServerDescription; }

        // ------------------------------------------------------------ IDirectContext3DServer
        public string GetApplicationId() { return ""; }
        public string GetSourceId() { return ""; }
        public bool UsesHandles() { return false; }
        public bool UseInTransparentPass(View view) { return false; }

        public bool CanExecute(View view)
        {
            if (!InteractionEngine.IsCurrent(Tool)) return false;
            return !(view is ViewSheet) && !(view is ViewSchedule);
        }

        public void RenderScene(View view, DisplayStyle displayStyle)
        {
            try
            {
                DrawBatch batch = BuildFrame(view);
                if (batch == null) return;

                batch.Draw();

                // the previous frame may still be in flight on the GPU: dispose it only now
                if (_previous != null) _previous.Dispose();
                _previous = batch;
            }
            catch (Exception ex) { Debug.WriteLine("[MepWizard] RenderScene (" + ServerName + "): " + ex); }
        }

        /// <summary>Releases the last frame's buffers (call from OnShutdown after the server was removed).</summary>
        public void ReleaseBuffers()
        {
            if (_previous != null) { _previous.Dispose(); _previous = null; }
        }

        /// <summary>Minimal bounding box used when there is nothing to draw.</summary>
        protected static Outline EmptyBox()
        {
            return new Outline(XYZ.Zero, new XYZ(1e-3, 1e-3, 1e-3));
        }
    }
}
