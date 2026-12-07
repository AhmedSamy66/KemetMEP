using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Electrical;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.DB.Plumbing;

namespace MepWizard.Branch
{
    /// <summary>One entry of a size list.</summary>
    internal sealed class SizeOption
    {
        public double Nominal;   // size in feet (what the element's size parameter takes)
        public string Text;      // shown in the bar, formatted with the project units
    }
}
