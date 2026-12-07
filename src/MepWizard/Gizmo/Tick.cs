using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.Revit.DB;

namespace MepWizard.Gizmo
{
    internal sealed class Tick
    {
        public XYZ Direction;   // actual direction of the new element (includes the slope in Drain mode)
        public XYZ VisDir;      // where the tick sits on the drawn ring (without the slope)
        public int Ring;        // 0 = cross-section circle, 1 = vertical half circle, 2 = horizontal half circle
        public double AngleDeg;
    }
}
