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
}
