using System;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.DB.Plumbing;

namespace Hangers.Helpers
{
    /// <summary>Reads MEP element parameters through built-in ids (independent of the Revit UI language).</summary>
    internal static class MepParameterHelper
    {
        public static double GetInsulationThickness(Element element)
        {
            Parameter parameter = element.get_Parameter(BuiltInParameter.RBS_REFERENCE_INSULATION_THICKNESS);
            return (parameter != null && parameter.HasValue) ? parameter.AsDouble() : 0.0;
        }

        /// <summary>False when the element has no slope value (for example a vertical pipe).</summary>
        public static bool TryGetSlope(Element element, out double slope)
        {
            BuiltInParameter slopeParameter = element is Duct ? BuiltInParameter.RBS_DUCT_SLOPE : BuiltInParameter.RBS_PIPE_SLOPE;
            Parameter parameter = element.get_Parameter(slopeParameter);
            slope = 0.0;
            if (parameter != null && parameter.HasValue)
            {
                slope = parameter.AsDouble();
                return true;
            }

            // Revit leaves Slope empty on some sloped elements: take it from the axis instead of skipping the element.
            LocationCurve location = element.Location as LocationCurve;
            Line line = location == null ? null : location.Curve as Line;
            if (line == null) return false;
            XYZ run = line.GetEndPoint(1).Subtract(line.GetEndPoint(0));
            double horizontal = Math.Sqrt(run.X * run.X + run.Y * run.Y);
            if (horizontal < 1e-9) return false;
            slope = Math.Abs(run.Z) / horizontal;
            return true;
        }

        public static double GetOuterDiameter(Pipe pipe)
        {
            Parameter parameter = pipe.get_Parameter(BuiltInParameter.RBS_PIPE_OUTER_DIAMETER);
            return (parameter != null && parameter.HasValue) ? parameter.AsDouble() : pipe.Diameter;
        }
    }
}
