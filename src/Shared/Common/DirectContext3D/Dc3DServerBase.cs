using System;
using System.Diagnostics;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.DirectContext3D;
using Autodesk.Revit.DB.ExternalService;

namespace Kemet.Dc3D
{
    /// <summary>
    /// The shared plumbing of every DirectContext3D server: registration data, "draw only when my tool is current / only in
    /// views that can show it", building one <see cref="DrawBatch"/> per frame and keeping the previous frame's buffers alive
    /// until the next frame has been drawn. A concrete server only implements <see cref="BuildFrame"/> and
    /// <see cref="GetBoundingBox"/>.
    /// </summary>
    internal abstract class Dc3DServerBase : IDirectContext3DServer
    {
        private DrawBatch _previous;
        private readonly RenderGuard _ownGuard = new RenderGuard();

        // ------------------------------------------------------------ what a server provides
        /// <summary>A fixed, unique GUID per server (never reuse one between add-ins; never change it afterwards).</summary>
        protected abstract Guid ServerId { get; }
        protected abstract string ServerName { get; }
        protected abstract string ServerDescription { get; }
        protected virtual string ServerVendor { get { return "KEMET"; } }

        /// <summary>The tool whose state is drawn. Null = a static server that draws whenever <see cref="ShouldDraw"/> says so.</summary>
        protected virtual Dc3DTool Tool { get { return null; } }

        /// <summary>Builds this frame, or returns null to skip it (nothing to draw / camera not ready).</summary>
        protected abstract DrawBatch BuildFrame(View view);

        /// <summary>
        /// Box that contains EVERYTHING drawn this frame. Revit culls the server when this box is outside the view, so a box
        /// that is too small makes shapes vanish at some zoom levels; give it a generous margin (shapes that keep a constant
        /// pixel size grow in model units when the user zooms out).
        /// </summary>
        public abstract Outline GetBoundingBox(View view);

        protected virtual bool ShouldDraw(View view)
        {
            Dc3DTool t = Tool;
            return t == null || Dc3DEngine.IsCurrent(t);
        }

        /// <summary>Sheets and schedules have no model space.</summary>
        protected virtual bool SupportsView(View view)
        {
            return !(view is ViewSheet) && !(view is ViewSchedule);
        }

        /// <summary>True when the frame has semi-transparent colours (they are then rendered in the transparent pass).</summary>
        protected virtual bool UseTransparentPass { get { return false; } }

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
        public bool UseInTransparentPass(View view) { return UseTransparentPass; }

        public bool CanExecute(View view)
        {
            if (view == null || !SupportsView(view)) return false;
            return ShouldDraw(view);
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
            catch (Exception ex) { Debug.WriteLine("[Dc3D] RenderScene (" + ServerName + "): " + ex); }
        }

        // ------------------------------------------------------------ helpers for BuildFrame
        /// <summary>
        /// Captures the camera of this frame (also stores it for hover). Null = transitional frame: return null from BuildFrame,
        /// a redraw has been requested already.
        /// </summary>
        protected CameraSnapshot BeginFrame(View view)
        {
            Dc3DTool t = Tool;
            if (t != null) return t.BeginRender(view);
            return Dc3DRender.Begin(view, _ownGuard, Dc3DEngine.RequestRedraw);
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

    /// <summary>Grows a box point by point (with a margin) for <see cref="Dc3DServerBase.GetBoundingBox"/>.</summary>
    internal sealed class OutlineBuilder
    {
        private double _minX = double.MaxValue, _minY = double.MaxValue, _minZ = double.MaxValue;
        private double _maxX = double.MinValue, _maxY = double.MinValue, _maxZ = double.MinValue;

        public bool IsEmpty { get { return _minX > _maxX; } }

        public OutlineBuilder Grow(XYZ p, double margin)
        {
            _minX = Math.Min(_minX, p.X - margin); _maxX = Math.Max(_maxX, p.X + margin);
            _minY = Math.Min(_minY, p.Y - margin); _maxY = Math.Max(_maxY, p.Y + margin);
            _minZ = Math.Min(_minZ, p.Z - margin); _maxZ = Math.Max(_maxZ, p.Z + margin);
            return this;
        }

        /// <summary>The box, or a tiny box when nothing was added.</summary>
        public Outline ToOutline()
        {
            if (IsEmpty) return new Outline(XYZ.Zero, new XYZ(1e-3, 1e-3, 1e-3));
            return new Outline(new XYZ(_minX, _minY, _minZ), new XYZ(_maxX, _maxY, _maxZ));
        }
    }
}
