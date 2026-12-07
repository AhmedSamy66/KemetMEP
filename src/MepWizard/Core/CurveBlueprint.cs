using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Electrical;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.DB.Plumbing;

namespace MepWizard.Core
{
    /// <summary>Everything needed to create a new MEP curve "like" a source element (type, system type, level).</summary>
    internal sealed class CurveBlueprint
    {
        public MEPCurve Source;
        public MepKind Kind;
        public ElementId TypeId;
        public ElementId SystemTypeId;   // Pipe / Duct only
        public ElementId LevelId;

        /// <summary>
        /// Sizes (parameter, value in feet) for new elements instead of the source's size: Diameter for a pipe or a round duct,
        /// Width and Height for a rectangular duct or a cable tray. Null = keep the source size.
        /// </summary>
        public List<KeyValuePair<BuiltInParameter, double>> SizeOverrides;
    }
}
