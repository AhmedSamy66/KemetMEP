using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Electrical;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.DB.Plumbing;
using MepWizard.Core;

namespace MepWizard.Branch
{
    /// <summary>One entry of a size list.</summary>
    internal sealed class SizeOption
    {
        public double Nominal;   // size in feet (what the element's size parameter takes)
        public string Text;      // shown in the bar, formatted with the project units
    }

    /// <summary>One value of the size bar together with what is needed to apply it to the new element.</summary>
    internal sealed class SizeField : SizeBarField
    {
        public BuiltInParameter Parameter;   // size parameter of the new element
        public List<SizeOption> Options;     // largest first (same order as Texts)
        public int OriginalIndex;            // the element's own size
        public ForgeTypeId Unit;             // unit a typed number is in (the project's unit for this size)

        /// <summary>The "Slope" value of Drain mode (options are percentages) instead of a size.</summary>
        public bool IsSlope;

        /// <summary>Turns a typed number into the units of <see cref="Options"/>; null = project size unit to feet.</summary>
        public Func<double, double> TypedConverter;

        /// <summary>Index of the size closest to a typed number (given in the project's unit for this size).</summary>
        public int NearestIndex(double typed)
        {
            double feet = TypedConverter != null ? TypedConverter(typed) : SizeLists.ToFeet(Unit, typed);
            int best = Selected;
            double bestDiff = double.MaxValue;
            for (int i = 0; i < Options.Count; i++)
            {
                double diff = Math.Abs(Options[i].Nominal - feet);
                if (diff < bestDiff - 1e-9) { bestDiff = diff; best = i; }   // a tie keeps the larger size (earlier in the list)
            }
            return best;
        }
    }

    /// <summary>The sizes the size bar offers for the element a Branch is made from.</summary>
    internal static class SizeLists
    {
        private const double Tolerance = 1e-5;   // feet

        /// <summary>
        /// Pipe: Diameter, the pipe's own size and every smaller size of its segment.
        /// Duct: Diameter (round) or Width and Height (rectangular, oval), every size of the duct size table.
        /// Cable tray: Width and Height, every size of the cable tray size table.
        /// Returns null when there is nothing to choose from.
        /// </summary>
        public static List<SizeField> For(MEPCurve curve, MepKind kind)
        {
            var fields = new List<SizeField>();
            try
            {
                Document doc = curve.Document;
                Units units = doc.GetUnits();

                switch (kind)
                {
                    case MepKind.Pipe:
                    {
                        Pipe pipe = curve as Pipe;
                        if (pipe == null) return null;

                        var sizes = new List<MEPSize>();
                        PipeSegment segment = pipe.PipeSegment;
                        if (segment != null)
                            foreach (MEPSize s in segment.GetSizes()) sizes.Add(s);

                        // never larger than the pipe itself
                        Add(fields, curve, "Diameter", BuiltInParameter.RBS_PIPE_DIAMETER_PARAM, sizes, true, true, units, SpecTypeId.PipeSize);
                        break;
                    }
                    case MepKind.Duct:
                    {
                        ConnectorProfileType profile = ProfileOf(curve);
                        DuctShape shape = profile == ConnectorProfileType.Round ? DuctShape.Round
                                        : profile == ConnectorProfileType.Oval ? DuctShape.Oval
                                        : DuctShape.Rectangular;

                        var sizes = new List<MEPSize>();
                        foreach (MEPSize s in DuctSizeSettings.GetDuctSizeSettings(doc)[shape]) sizes.Add(s);

                        if (shape == DuctShape.Round)
                        {
                            Add(fields, curve, "Diameter", BuiltInParameter.RBS_CURVE_DIAMETER_PARAM, sizes, false, true, units, SpecTypeId.DuctSize);
                        }
                        else
                        {
                            Add(fields, curve, "Width", BuiltInParameter.RBS_CURVE_WIDTH_PARAM, sizes, false, true, units, SpecTypeId.DuctSize);
                            Add(fields, curve, "Height", BuiltInParameter.RBS_CURVE_HEIGHT_PARAM, sizes, false, true, units, SpecTypeId.DuctSize);
                        }
                        break;
                    }
                    case MepKind.CableTray:
                    {
                        var sizes = new List<MEPSize>();
                        foreach (MEPSize s in CableTraySizes.GetCableTraySizes(doc)) sizes.Add(s);

                        Add(fields, curve, "Width", BuiltInParameter.RBS_CABLETRAY_WIDTH_PARAM, sizes, false, false, units, SpecTypeId.CableTraySize);
                        Add(fields, curve, "Height", BuiltInParameter.RBS_CABLETRAY_HEIGHT_PARAM, sizes, false, false, units, SpecTypeId.CableTraySize);
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[MepWizard] SizeLists: " + ex.Message);
                return null;
            }
            return fields.Count > 0 ? fields : null;
        }

        /// <summary>
        /// Drain mode: the slopes of the project (Pipe Settings, percentages) plus the slope from this add-in's settings,
        /// which is the one selected at first. Null when there is nothing to choose from.
        /// </summary>
        public static SizeField SlopeField(Document doc, double currentPercent)
        {
            try
            {
                var values = new List<double>();
                foreach (double slope in PipeSettings.GetPipeSettings(doc).GetPipeSlopes())
                    if (!values.Exists(known => Math.Abs(known - slope) < 1e-6)) values.Add(slope);
                if (!values.Exists(known => Math.Abs(known - currentPercent) < 1e-6)) values.Add(currentPercent);
                if (values.Count < 2) return null;

                values.Sort((a, b) => b.CompareTo(a));   // largest first, like the sizes

                var options = new List<SizeOption>();
                foreach (double value in values)
                    options.Add(new SizeOption { Nominal = value, Text = value.ToString("0.##", CultureInfo.InvariantCulture) + " %" });

                int original = values.FindIndex(known => Math.Abs(known - currentPercent) < 1e-6);
                return new SizeField
                {
                    Label = "Slope",
                    IsSlope = true,
                    Options = options,
                    Texts = options.ConvertAll(option => option.Text).ToArray(),
                    Selected = original,
                    OriginalIndex = original,
                    TypedConverter = typed => typed   // a typed number is already a percentage
                };
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[MepWizard] SlopeField: " + ex.Message);
                return null;
            }
        }

        /// <summary>Adds one value to the list unless there is nothing to choose from.</summary>
        private static void Add(List<SizeField> fields, MEPCurve curve, string label, BuiltInParameter parameter,
                                List<MEPSize> sizes, bool onlyUpToCurrent, bool requireUsedInSizeLists,
                                Units units, ForgeTypeId spec)
        {
            Parameter p = curve.get_Parameter(parameter);
            if (p == null || !p.HasValue) return;
            double current = p.AsDouble();

            // the element's own size is always in the list, even if the size table does not have it
            var values = new List<double> { current };
            foreach (MEPSize size in sizes)
            {
                double d = size.NominalDiameter;
                if (requireUsedInSizeLists && !size.UsedInSizeLists) continue;
                if (onlyUpToCurrent && d > current + Tolerance) continue;
                if (values.Exists(known => Math.Abs(known - d) < Tolerance)) continue;
                values.Add(d);
            }
            if (values.Count < 2) return;

            values.Sort((a, b) => b.CompareTo(a));   // largest first

            var options = new List<SizeOption>();
            foreach (double value in values)
                options.Add(new SizeOption { Nominal = value, Text = Format(units, spec, value) });

            int original = values.FindIndex(known => Math.Abs(known - current) < Tolerance);
            fields.Add(new SizeField
            {
                Label = label,
                Parameter = parameter,
                Options = options,
                Texts = options.ConvertAll(option => option.Text).ToArray(),
                Selected = original,
                OriginalIndex = original,
                Unit = DisplayUnit(units, spec)
            });
        }

        private static ConnectorProfileType ProfileOf(MEPCurve curve)
        {
            foreach (Connector c in curve.ConnectorManager.Connectors) return c.Shape;
            return ConnectorProfileType.Rectangular;
        }

        /// <summary>The unit the project shows this kind of size in (what a typed number means). Null when it cannot be read.</summary>
        private static ForgeTypeId DisplayUnit(Units units, ForgeTypeId spec)
        {
            try { return units.GetFormatOptions(spec).GetUnitTypeId(); }
            catch { return null; }
        }

        /// <summary>A number typed in the project's unit, converted to feet (millimetres when the unit is unknown).</summary>
        public static double ToFeet(ForgeTypeId unit, double value)
        {
            try { if (unit != null) return UnitUtils.ConvertToInternalUnits(value, unit); }
            catch { }
            return value / 304.8;
        }

        private static string Format(Units units, ForgeTypeId spec, double feet)
        {
            try { return UnitFormatUtils.Format(units, spec, feet, false); }
            catch { return (feet * 304.8).ToString("0.#", CultureInfo.InvariantCulture) + " mm"; }
        }
    }
}
