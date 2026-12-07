using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;

namespace Kemet.Dc3D
{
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
}
