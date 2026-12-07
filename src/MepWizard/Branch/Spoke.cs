using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI.Selection;

namespace MepWizard.Branch
{
    /// <summary>One line of the branch gizmo = one possible branch direction.</summary>
    internal sealed class Spoke
    {
        public XYZ Direction;     // unit direction of the branch
        public double AngleDeg;   // 0 = U, grows towards V
        public double SlopeK;     // rise/run (Drain only): positive = the branch rises with distance, i.e. falls towards the pipe
        public XYZ Inner, Outer;  // end points of the line (updated with the zoom)

        /// <summary>
        /// Only for the lines that take the drain slope: the horizontal direction (unit) the slope is added to.
        /// Null for every other line (they never change with the slope).
        /// </summary>
        public XYZ FlatDirection;

        /// <summary>Gives this line another slope (rise/run), keeping its horizontal direction.</summary>
        public void ApplySlope(double slopeK)
        {
            if (FlatDirection == null) return;
            SlopeK = slopeK;
            Direction = (FlatDirection + XYZ.BasisZ * slopeK).Normalize();
        }
    }
}
