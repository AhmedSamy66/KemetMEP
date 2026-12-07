using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI.Selection;
using MepWizard.Core;

namespace MepWizard.Branch
{
    internal sealed class BranchHandle
    {
        public ElementId CurveId;   // the picked element
        public MepKind Kind;
        public XYZ Origin;          // point on the element axis (projection of the pick point)
        public XYZ Axis;            // element direction = normal of the gizmo plane
        public XYZ U, V;            // two axes in the cross-section plane (V up)

        public double ElementRadius;    // radius of the circle around the section (outer radius for pipes)
        public double ElementSize;      // diameter (round) or largest dimension (rectangular)
        public double BaseRadius;       // ring radius without any zoom compensation
        public double SpokeLength;      // line length (feet) at BaseRadius
        public double Radius = 1.0;     // current ring radius - recomputed on every render
        public List<Spoke> Spokes = new List<Spoke>();

        // ---- size bar
        public List<SizeField> SizeFields;    // what the size bar shows: Diameter, or Width and Height (null = no bar)
        public SizeBarField[] BarFields;      // the same fields as the bar sees them

        public bool HasSizeChoice { get { return SizeFields != null && SizeFields.Count > 0; } }

        /// <summary>Drain mode on a pipe: the slope value of the size bar (null when the bar has none).</summary>
        public SizeField SlopeField
        {
            get
            {
                if (SizeFields == null) return null;
                foreach (SizeField f in SizeFields) if (f.IsSlope) return f;
                return null;
            }
        }

        /// <summary>Applies the slope chosen in the size bar to every line that takes the slope from the settings.</summary>
        public void ApplySlope()
        {
            SizeField f = SlopeField;
            if (f == null) return;
            double slopeK = f.Options[f.Selected].Nominal / 100.0;   // the list holds percentages
            foreach (Spoke s in Spokes)
            {
                if (s.FlatDirection == null) continue;
                s.ApplySlope(slopeK);
                Place(s);
            }
        }

        /// <summary>The sizes changed in the bar as (parameter, value in feet); null when every size is kept.</summary>
        public List<KeyValuePair<BuiltInParameter, double>> ChosenSizes()
        {
            if (SizeFields == null) return null;
            List<KeyValuePair<BuiltInParameter, double>> list = null;
            foreach (SizeField f in SizeFields)
            {
                if (f.IsSlope || f.Selected == f.OriginalIndex) continue;   // the slope changes the directions, not the element size
                if (list == null) list = new List<KeyValuePair<BuiltInParameter, double>>();
                list.Add(new KeyValuePair<BuiltInParameter, double>(f.Parameter, f.Options[f.Selected].Nominal));
            }
            return list;
        }

        /// <summary>When the ring is enlarged to keep the pixel minimum, the lines grow by the same factor.</summary>
        private double Scale { get { return BaseRadius > 1e-9 ? Math.Max(1.0, Radius / BaseRadius) : 1.0; } }

        /// <summary>Farthest distance from the centre (end of the lines).</summary>
        public double OuterReach { get { return Radius + SpokeLength * Scale; } }

        public void UpdateRadius(double r)
        {
            if (Math.Abs(r - Radius) < 1e-9) return;
            Radius = r;
            foreach (Spoke s in Spokes) Place(s);
        }

        public void Place(Spoke s)
        {
            s.Inner = Origin + s.Direction * Radius;
            s.Outer = Origin + s.Direction * OuterReach;
        }
    }
}
