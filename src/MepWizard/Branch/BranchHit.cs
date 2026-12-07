using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI.Selection;
using MepWizard.Core;

namespace MepWizard.Branch
{
    /// <summary>A spoke of the branch gizmo: hovered or chosen.</summary>
    internal sealed class BranchHit : PickTarget
    {
        public readonly BranchHandle Handle;
        public readonly Spoke Spoke;

        public BranchHit(BranchHandle handle, Spoke spoke)
        {
            Handle = handle;
            Spoke = spoke;
            CurveId = handle.CurveId;
            Kind = handle.Kind;
            Origin = handle.Origin;
            Direction = spoke.Direction;
        }

        public override string Note
        {
            get
            {
                if (Math.Abs(Spoke.SlopeK) <= 1e-9) return null;
                return "Drain slope " + (Spoke.SlopeK * 100.0).ToString("0.##", CultureInfo.InvariantCulture) + "%";
            }
        }

        public override bool IsSameAs(PickTarget other)
        {
            BranchHit h = other as BranchHit;
            return h != null && h.Handle == Handle && h.Spoke == Spoke;
        }
    }
}
