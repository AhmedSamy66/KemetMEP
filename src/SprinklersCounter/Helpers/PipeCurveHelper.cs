using Autodesk.Revit.DB;
using Autodesk.Revit.UI.Selection;

namespace SprinklersCounter.Helpers
{
    /// <summary>Positions on the location curve of a pipe and clicked points.</summary>
    internal static class PipeCurveHelper
    {
        private const double MiddleOfCurve = 0.5;

        /// <summary>The point Revit reports for a click, or null when it reports none.</summary>
        public static XYZ TryGetPickPoint(Reference reference)
        {
            try
            {
                return reference.GlobalPoint;
            }
            catch (Autodesk.Revit.Exceptions.InvalidOperationException)
            {
                return null;
            }
        }

        /// <summary>Where on the curve (0 = start, 1 = end) the point is closest; the middle when there is no point.</summary>
        public static double GetNormalizedParameter(Curve curve, XYZ point)
        {
            if (point == null) return MiddleOfCurve;

            IntersectionResult projection = curve.Project(point);
            if (projection == null) return MiddleOfCurve;

            return curve.ComputeNormalizedParameter(projection.Parameter);
        }
    }
}
