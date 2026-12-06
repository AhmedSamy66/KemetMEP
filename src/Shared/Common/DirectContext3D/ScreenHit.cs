using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;

namespace Kemet.Dc3D
{
    /// <summary>
    /// A shape that can be hovered / clicked. It is NOT what gets drawn: the server draws whatever it wants; the tool keeps a
    /// parallel list of ScreenShapes (same geometry) and asks them how far the mouse is, in PIXELS. Testing in screen space
    /// makes hover feel the same at every zoom level and in perspective views.
    /// </summary>
    internal abstract class ScreenShape
    {
        /// <summary>Whatever the tool needs to know about the shape (an id, a model object, a spoke...).</summary>
        public object Tag;

        /// <summary>Higher wins when several shapes are inside the pick radius (handles over lines, say).</summary>
        public int Priority;

        /// <summary>Own pick radius in pixels; 0 = use <see cref="Dc3DOptions.PickRadiusPx"/>.</summary>
        public double RadiusPx;

        /// <summary>
        /// Distance in pixels from the mouse to the shape (0 when inside a filled shape). Return
        /// <see cref="double.PositiveInfinity"/> when the shape cannot be tested (behind the camera). depth = distance of the
        /// nearest point along the view direction, used to prefer the closer shape when two overlap.
        /// </summary>
        public abstract double Distance(CameraSnapshot cam, double mx, double my, double w, double h, out double depth);
    }

    /// <summary>A marker / grip at one point.</summary>
    internal sealed class PointShape : ScreenShape
    {
        public XYZ P;
        public PointShape(XYZ p) { P = p; }

        public override double Distance(CameraSnapshot cam, double mx, double my, double w, double h, out double depth)
        {
            depth = double.MaxValue;
            double sx, sy;
            if (!cam.TryProject(P, w, h, out sx, out sy)) return double.PositiveInfinity;
            depth = cam.DepthOf(P);
            return Math.Sqrt((sx - mx) * (sx - mx) + (sy - my) * (sy - my));
        }
    }

    /// <summary>A straight line between two points (a spoke, an axis, an edge).</summary>
    internal sealed class SegmentShape : ScreenShape
    {
        public XYZ A, B;
        public SegmentShape(XYZ a, XYZ b) { A = a; B = b; }

        public override double Distance(CameraSnapshot cam, double mx, double my, double w, double h, out double depth)
        {
            depth = double.MaxValue;
            double ax, ay, bx, by;
            if (!cam.TryProject(A, w, h, out ax, out ay)) return double.PositiveInfinity;
            if (!cam.TryProject(B, w, h, out bx, out by)) return double.PositiveInfinity;
            depth = Math.Min(cam.DepthOf(A), cam.DepthOf(B));
            return RayMath.DistToSegment(mx, my, ax, ay, bx, by);
        }
    }

    /// <summary>A polyline (open or closed): the distance is the one to the nearest edge.</summary>
    internal sealed class PolylineShape : ScreenShape
    {
        public IList<XYZ> Points;
        public bool Closed;
        public PolylineShape(IList<XYZ> points, bool closed) { Points = points; Closed = closed; }

        public override double Distance(CameraSnapshot cam, double mx, double my, double w, double h, out double depth)
        {
            depth = double.MaxValue;
            double best = double.PositiveInfinity;
            int n = Points.Count;
            int edges = Closed ? n : n - 1;
            for (int i = 0; i < edges; i++)
            {
                XYZ a = Points[i], b = Points[(i + 1) % n];
                double ax, ay, bx, by;
                if (!cam.TryProject(a, w, h, out ax, out ay)) continue;
                if (!cam.TryProject(b, w, h, out bx, out by)) continue;
                double d = RayMath.DistToSegment(mx, my, ax, ay, bx, by);
                if (d < best) { best = d; depth = Math.Min(cam.DepthOf(a), cam.DepthOf(b)); }
            }
            return best;
        }
    }

    /// <summary>A circle (ring) in 3D: the distance is the one to the ring line, sampled in <see cref="Segments"/> pieces.</summary>
    internal sealed class RingShape : ScreenShape
    {
        public XYZ Centre, U, V;
        public double Radius;
        public int Segments = 48;

        public RingShape(XYZ centre, XYZ u, XYZ v, double radius) { Centre = centre; U = u; V = v; Radius = radius; }

        public override double Distance(CameraSnapshot cam, double mx, double my, double w, double h, out double depth)
        {
            depth = double.MaxValue;
            double best = double.PositiveInfinity;
            double px = 0, py = 0;
            bool havePrev = false;
            for (int i = 0; i <= Segments; i++)
            {
                XYZ p = DrawBatch.OnCircle(Centre, U, V, Radius, 360.0 * i / Segments);
                double sx, sy;
                if (!cam.TryProject(p, w, h, out sx, out sy)) { havePrev = false; continue; }
                if (havePrev)
                {
                    double d = RayMath.DistToSegment(mx, my, px, py, sx, sy);
                    if (d < best) { best = d; depth = cam.DepthOf(p); }
                }
                px = sx; py = sy; havePrev = true;
            }
            return best;
        }
    }

    /// <summary>A filled planar polygon (a face, a panel): 0 inside, otherwise the distance to its outline.</summary>
    internal sealed class PolygonShape : ScreenShape
    {
        public IList<XYZ> Points;
        public PolygonShape(IList<XYZ> points) { Points = points; }

        public override double Distance(CameraSnapshot cam, double mx, double my, double w, double h, out double depth)
        {
            depth = double.MaxValue;
            int n = Points.Count;
            if (n < 3) return double.PositiveInfinity;

            double[] xs = new double[n], ys = new double[n];
            for (int i = 0; i < n; i++)
            {
                if (!cam.TryProject(Points[i], w, h, out xs[i], out ys[i])) return double.PositiveInfinity;
                depth = Math.Min(depth, cam.DepthOf(Points[i]));
            }
            if (RayMath.PointInPolygon(mx, my, xs, ys)) return 0.0;

            double best = double.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                best = Math.Min(best, RayMath.DistToSegment(mx, my, xs[i], ys[i], xs[j], ys[j]));
            }
            return best;
        }
    }

    internal static class ScreenHits
    {
        /// <summary>
        /// The shape the mouse is over: among the shapes closer than their pick radius, the highest Priority wins, then the
        /// smallest pixel distance, then (when two are within half a pixel of each other) the one closer to the eye.
        /// Returns null when nothing is under the mouse.
        /// </summary>
        public static ScreenShape FindNearest(IEnumerable<ScreenShape> shapes, CameraSnapshot cam,
                                              double mx, double my, double w, double h)
        {
            ScreenShape best = null;
            double bestDist = double.PositiveInfinity, bestDepth = double.MaxValue;
            foreach (ScreenShape s in shapes)
            {
                double depth;
                double d = s.Distance(cam, mx, my, w, h, out depth);
                double limit = s.RadiusPx > 0 ? s.RadiusPx : Dc3DOptions.PickRadiusPx;
                if (d > limit) continue;

                bool better;
                if (best == null) better = true;
                else if (s.Priority != best.Priority) better = s.Priority > best.Priority;
                else if (Math.Abs(d - bestDist) < 0.5) better = depth < bestDepth;
                else better = d < bestDist;

                if (better) { best = s; bestDist = d; bestDepth = depth; }
            }
            return best;
        }
    }
}
