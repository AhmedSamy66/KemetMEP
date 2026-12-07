using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;

namespace Kemet.Dc3D
{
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
}
