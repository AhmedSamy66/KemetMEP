using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;

namespace Kemet.Dc3D
{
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
}
