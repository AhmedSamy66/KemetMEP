using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;

namespace Kemet.Dc3D
{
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
}
