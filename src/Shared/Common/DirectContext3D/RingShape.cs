using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;

namespace Kemet.Dc3D
{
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
}
