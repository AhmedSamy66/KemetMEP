using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI.Selection;

namespace MepWizard.Branch
{
    /// <summary>Only straight pipes, ducts and cable trays can be picked for a branch.</summary>
    internal sealed class BranchPickFilter : ISelectionFilter
    {
        public bool AllowElement(Element e)
        {
            if (BranchBuilder.GetKind(e) == null) return false;
            var lc = e.Location as LocationCurve;
            return lc != null && lc.Curve is Line;
        }

        // for PointOnElement the element-level filter is enough
        public bool AllowReference(Reference reference, XYZ position) { return true; }
    }
}
