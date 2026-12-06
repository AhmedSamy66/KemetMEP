using System;
using Autodesk.Revit.DB;
using DCCamera = Autodesk.Revit.DB.DirectContext3D.Camera;

namespace Kemet.Dc3D
{
    /// <summary>
    /// A copy of the view camera (taken from DrawContext during a render) used for projection, picking rays and
    /// "constant size on screen" maths. Safe to keep and to use later from Idling (it holds plain numbers only).
    /// </summary>
    internal sealed class CameraSnapshot
    {
        public ElementId ViewId;
        public XYZ Eye, Forward, Up, Right;
        public double HExtent, VExtent, HOffset, VOffset, TargetDistance;
        public bool Perspective;
        public double ViewportW = 1000, ViewportH = 700;   // size in pixels of the view this camera belongs to

        public static CameraSnapshot From(DCCamera c, ElementId viewId)
        {
            XYZ fwd = c.ViewDirection.Normalize();
            XYZ up = c.UpDirection.Normalize();
            return new CameraSnapshot
            {
                ViewId = viewId,
                Eye = c.EyePosition,
                Forward = fwd,
                Up = up,
                Right = fwd.CrossProduct(up).Normalize(),
                HExtent = c.HorizontalExtent,
                VExtent = c.VerticalExtent,
                HOffset = c.HorizontalOffset,
                VOffset = c.VerticalOffset,
                TargetDistance = c.TargetDistance,
                // compared by name so we do not depend on the enum member names
                Perspective = c.ProjectionMethod.ToString()
                               .IndexOf("Persp", StringComparison.OrdinalIgnoreCase) >= 0
            };
        }

        /// <summary>3D point -> pixel inside the view (origin = top-left corner of the view). False when behind the camera.</summary>
        public bool TryProject(XYZ p, double widthPx, double heightPx, out double sx, out double sy)
        {
            sx = sy = 0;
            XYZ v = p - Eye;
            double depth = v.DotProduct(Forward);
            double scale = 1.0;
            if (Perspective)
            {
                if (depth <= 1e-6) return false;      // behind the camera
                scale = TargetDistance / depth;       // bring it back to the target plane
            }
            double x = v.DotProduct(Right) * scale - HOffset;
            double y = v.DotProduct(Up) * scale - VOffset;
            double nx = x / (HExtent * 0.5);
            double ny = y / (VExtent * 0.5);
            sx = (nx * 0.5 + 0.5) * widthPx;
            sy = (0.5 - ny * 0.5) * heightPx;
            return true;
        }

        /// <summary>Pixel inside the view -> 3D ray (inverse of <see cref="TryProject"/>).</summary>
        public bool TryRay(double mx, double my, double widthPx, double heightPx, out XYZ origin, out XYZ dir)
        {
            origin = null; dir = null;
            if (widthPx <= 0 || heightPx <= 0) return false;
            double nx = (mx / widthPx - 0.5) * 2.0;
            double ny = (0.5 - my / heightPx) * 2.0;
            double x = nx * HExtent * 0.5 + HOffset;
            double y = ny * VExtent * 0.5 + VOffset;
            if (Perspective)
            {
                XYZ pt = Eye + Forward * TargetDistance + Right * x + Up * y;
                origin = Eye;
                dir = (pt - Eye).Normalize();
            }
            else
            {
                origin = Eye + Right * x + Up * y;
                dir = Forward;
            }
            return true;
        }

        /// <summary>Model units (feet) per screen pixel at the given point; -1 when the point is behind the camera.</summary>
        public double WorldPerPixel(XYZ p)
        {
            if (ViewportW <= 0) return -1;
            double wpp = HExtent / ViewportW;
            if (!Perspective) return wpp;
            double depth = (p - Eye).DotProduct(Forward);
            if (depth <= 1e-6) return -1;
            return wpp * depth / TargetDistance;
        }

        /// <summary>Distance along the view direction (orders shapes that overlap on screen). Smaller = closer to the eye.</summary>
        public double DepthOf(XYZ p) { return (p - Eye).DotProduct(Forward); }
    }
}
