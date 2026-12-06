using System;
using Autodesk.Revit.DB;

namespace Kemet.Dc3D
{
    /// <summary>
    /// The maths behind "what is the mouse pointing at in 3D". A mouse position becomes a ray with
    /// <see cref="CameraSnapshot.TryRay"/>; these helpers turn that ray into a point you can use.
    /// </summary>
    internal static class RayMath
    {
        /// <summary>
        /// Parameter t of the point <c>origin + dir * t</c> on a LINE that is closest to the mouse ray (the classic
        /// "drag along an axis" maths). False when the line points almost straight at the camera (t is then undefined).
        /// dir must be a unit vector.
        /// </summary>
        public static bool ClosestParamOnLine(XYZ rayOrigin, XYZ rayDir, XYZ lineOrigin, XYZ lineDir, out double t)
        {
            t = 0;
            XYZ w0 = lineOrigin - rayOrigin;
            double b = lineDir.DotProduct(rayDir);
            double dd = lineDir.DotProduct(w0);
            double e = rayDir.DotProduct(w0);
            double denom = 1.0 - b * b;
            if (Math.Abs(denom) < 1e-6) return false;
            t = (b * e - dd) / denom;
            return true;
        }

        /// <summary>Where the mouse ray hits a plane (work plane, floor, a face plane). False when parallel or behind the eye.</summary>
        public static bool RayPlane(XYZ rayOrigin, XYZ rayDir, XYZ planePoint, XYZ planeNormal, out XYZ hit)
        {
            hit = null;
            double denom = planeNormal.DotProduct(rayDir);
            if (Math.Abs(denom) < 1e-9) return false;
            double t = planeNormal.DotProduct(planePoint - rayOrigin) / denom;
            if (t < 0) return false;
            hit = rayOrigin + rayDir * t;
            return true;
        }

        /// <summary>Screen pixels covered by one foot along a direction at parameter t (to turn a pixel tolerance into feet).</summary>
        public static double PixelsPerFoot(CameraSnapshot cam, XYZ origin, XYZ dir, double t, double w, double h)
        {
            double x0, y0, x1, y1;
            if (!cam.TryProject(origin + dir * t, w, h, out x0, out y0)) return 0;
            if (!cam.TryProject(origin + dir * (t + 0.5), w, h, out x1, out y1)) return 0;
            return Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)) / 0.5;
        }

        /// <summary>Distance in pixels from a point to a 2D segment.</summary>
        public static double DistToSegment(double px, double py, double ax, double ay, double bx, double by)
        {
            double dx = bx - ax, dy = by - ay;
            double len2 = dx * dx + dy * dy;
            double t = len2 < 1e-9 ? 0.0 : ((px - ax) * dx + (py - ay) * dy) / len2;
            t = Math.Max(0.0, Math.Min(1.0, t));
            double cx = ax + t * dx, cy = ay + t * dy;
            return Math.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
        }

        /// <summary>Even-odd point-in-polygon test in 2D.</summary>
        public static bool PointInPolygon(double px, double py, double[] xs, double[] ys)
        {
            bool inside = false;
            for (int i = 0, j = xs.Length - 1; i < xs.Length; j = i++)
            {
                bool cross = (ys[i] > py) != (ys[j] > py) &&
                             px < (xs[j] - xs[i]) * (py - ys[i]) / (ys[j] - ys[i]) + xs[i];
                if (cross) inside = !inside;
            }
            return inside;
        }
    }
}
