using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;

namespace Kemet.Dc3D
{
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
