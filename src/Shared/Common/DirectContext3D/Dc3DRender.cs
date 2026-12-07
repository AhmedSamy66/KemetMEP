using System;
using System.Collections.Generic;
using System.Diagnostics;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace Kemet.Dc3D
{
    /// <summary>The camera / consistency part of a render, shared by tools and tool-less servers.</summary>
    internal static class Dc3DRender
    {
        public static CameraSnapshot Begin(View view, RenderGuard guard, Action requestRefresh)
        {
            bool consistent;
            CameraSnapshot cam = ViewCameras.Capture(view, out consistent);
            guard.RenderCount++;

            if (!consistent && guard.RetryCount < Dc3DOptions.MaxRenderRetries)
            {
                guard.RetryCount++;
                requestRefresh();
                if (guard.RenderCount <= 8)
                    Debug.WriteLine(string.Format(
                        "[Dc3D] render #{0} view={1} SKIPPED (camera aspect {2:F3} != viewport aspect {3:F3})",
                        guard.RenderCount, view.Id, cam.HExtent / cam.VExtent, cam.ViewportW / cam.ViewportH));
                return null;
            }

            ViewCameras.Set(cam);
            return cam;
        }
    }
}
