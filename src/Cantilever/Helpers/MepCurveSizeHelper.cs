using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Electrical;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.DB.Plumbing;

namespace Cantilever.Helpers
{
    /// <summary>Reads the size of the supported elements through the API (independent of the Revit UI language).</summary>
    internal static class MepCurveSizeHelper
    {
        /// <summary>The element kinds the add-in supports: ducts, pipes and cable trays.</summary>
        public static bool IsSupported(Element element)
        {
            return element is Duct || element is Pipe || element is CableTray;
        }

        /// <summary>
        /// Width (horizontal, across the element) and height of the element section. Pipes and round ducts: the diameter for both
        /// (the old add-in read Width / Height of every duct, which fails on round ducts).
        /// </summary>
        public static void GetSection(MEPCurve curve, out double width, out double height)
        {
            if (curve is Pipe || IsRoundDuct(curve))
            {
                width = curve.Diameter;
                height = curve.Diameter;
                return;
            }

            width = curve.Width;
            height = curve.Height;
        }

        /// <summary>Insulation thickness of a duct or pipe; 0 when there is none (and for cable trays).</summary>
        public static double GetInsulationThickness(MEPCurve curve)
        {
            if (!(curve is Duct) && !(curve is Pipe)) return 0.0;
            Parameter parameter = curve.get_Parameter(BuiltInParameter.RBS_REFERENCE_INSULATION_THICKNESS);
            return (parameter != null && parameter.HasValue) ? parameter.AsDouble() : 0.0;
        }

        private static bool IsRoundDuct(MEPCurve curve)
        {
            Duct duct = curve as Duct;
            return duct != null && duct.DuctType != null && duct.DuctType.Shape == ConnectorProfileType.Round;
        }
    }
}
