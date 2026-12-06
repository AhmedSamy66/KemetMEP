using System;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using MepWizard.Core;

namespace MepWizard.Gizmo
{
    /// <summary>
    /// Drain mode: the slope of the new pipe is taken from the pipe itself instead of the settings. It is inherited from the
    /// nearest pipe along the same run whose slope is a real drain slope, i.e. more than a flat pipe and well below 45 degrees
    /// (so a vertical, a horizontal or a 45 degree pipe never gives its "slope").
    /// </summary>
    internal static class DrainSlope
    {
        /// <summary>Only slopes (rise / run, in percent) strictly between these are inherited.</summary>
        public const double MinPercent = 0.005, MaxPercent = 10.0;

        /// <summary>The slope (percent) to inherit for a pipe, or null when the run has none (the settings value is used then).</summary>
        public static double? Inherit(MEPCurve start)
        {
            MEPCurve pipe = RunSearch.FindAlong(start, IsInheritable, true);
            return pipe == null ? (double?)null : PercentOf(pipe);
        }

        private static bool IsInheritable(MEPCurve curve)
        {
            if (!(curve is Pipe)) return false;
            double? percent = PercentOf(curve);
            return percent.HasValue && percent.Value > MinPercent && percent.Value < MaxPercent;
        }

        /// <summary>rise / run in percent; null for a vertical pipe (it has no run).</summary>
        private static double? PercentOf(MEPCurve curve)
        {
            Line line = RunSearch.LineOf(curve);
            if (line == null) return null;

            XYZ d = line.Direction;
            double run = Math.Sqrt(d.X * d.X + d.Y * d.Y);
            if (run < 1e-9) return null;
            return Math.Abs(d.Z) / run * 100.0;
        }
    }
}
