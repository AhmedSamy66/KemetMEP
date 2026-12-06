using System;
using System.Collections.Generic;
using System.Diagnostics;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.DirectContext3D;
using DCCamera = Autodesk.Revit.DB.DirectContext3D.Camera;

namespace Kemet.Dc3D
{
    /// <summary>
    /// One camera per view (several windows can show the same shapes with different zoom levels). The camera is captured
    /// during a render (the only place DrawContext is valid) and read later from Idling for hover and picking rays.
    /// </summary>
    internal static class ViewCameras
    {
        private static readonly Dictionary<ElementId, CameraSnapshot> Cameras = new Dictionary<ElementId, CameraSnapshot>();

        public static void Set(CameraSnapshot cam) { lock (Cameras) Cameras[cam.ViewId] = cam; }

        public static CameraSnapshot Get(ElementId viewId)
        {
            if (viewId == null) return null;
            lock (Cameras)
            {
                CameraSnapshot c;
                return Cameras.TryGetValue(viewId, out c) ? c : null;
            }
        }

        /// <summary>Forget every camera (document closed / add-in shutdown).</summary>
        public static void Clear() { lock (Cameras) Cameras.Clear(); }

        /// <summary>
        /// Reads the current camera and viewport size. Must be called from RenderScene.
        /// <paramref name="consistent"/> is false for a transitional frame (camera aspect does not match the view,
        /// which happens right after a layout change); callers should skip drawing and ask for a redraw.
        /// </summary>
        public static CameraSnapshot Capture(View view, out bool consistent)
        {
            CameraSnapshot cam;
            DCCamera c = DrawContext.GetCamera();
            try { cam = CameraSnapshot.From(c, view.Id); }
            finally { c.Dispose(); }   // the DrawContext camera is a native object: always dispose it

            // viewport size from the same render (falls back to the value measured in Idling)
            double vw, vh;
            bool fromRender = TryGetViewportFromRender(out vw, out vh);
            cam.ViewportW = fromRender ? vw : Dc3DEngine.ViewportW;
            cam.ViewportH = fromRender ? vh : Dc3DEngine.ViewportH;

            consistent = true;
            if (fromRender && Dc3DOptions.StrictCameraCheck && cam.VExtent > 0 && cam.ViewportH > 0)
            {
                double camAspect = cam.HExtent / cam.VExtent;
                double vpAspect = cam.ViewportW / cam.ViewportH;
                consistent = Math.Abs(camAspect - vpAspect) / vpAspect < Dc3DOptions.CameraAspectTolerance;
            }
            return cam;
        }

        // DrawContext.GetViewRectangle and its rectangle type are looked up through reflection, so the same source
        // builds against every Revit version (when it is missing the size measured in Idling is used instead).
        private static readonly System.Reflection.MethodInfo GetViewRectangleMethod =
            typeof(DrawContext).GetMethod("GetViewRectangle", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);

        private static bool TryGetViewportFromRender(out double w, out double h)
        {
            w = h = 0;
            if (GetViewRectangleMethod == null) return false;
            try { return TryReadSize(GetViewRectangleMethod.Invoke(null, null), out w, out h); }
            catch (Exception ex) { Debug.WriteLine("[Dc3D] GetViewRectangle failed: " + ex.Message); return false; }
        }

        private static bool TryReadSize(object rect, out double w, out double h)
        {
            w = h = 0;
            if (rect == null) return false;

            double l, r, t, b;
            if (TryGetNumber(rect, "Left", out l) && TryGetNumber(rect, "Right", out r) &&
                TryGetNumber(rect, "Top", out t) && TryGetNumber(rect, "Bottom", out b))
            {
                w = r - l; h = b - t;
            }
            else if (!(TryGetNumber(rect, "Width", out w) && TryGetNumber(rect, "Height", out h)))
                return false;

            return w > 0 && h > 0;
        }

        private static bool TryGetNumber(object obj, string name, out double value)
        {
            value = 0;
            try
            {
                Type type = obj.GetType();
                System.Reflection.PropertyInfo p = type.GetProperty(name);
                object v = p != null ? p.GetValue(obj, null) : null;
                if (v == null)
                {
                    System.Reflection.FieldInfo f = type.GetField(name);
                    v = f != null ? f.GetValue(obj) : null;
                }
                if (v == null) return false;
                value = Convert.ToDouble(v);
                return true;
            }
            catch { return false; }
        }
    }
}
