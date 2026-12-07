using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.Revit.DB;
using MepWizard.Core;

namespace MepWizard.Gizmo
{
    /// <summary>A tick of a gizmo handle: hovered or chosen.</summary>
    internal sealed class GizmoHit : PickTarget
    {
        public readonly GizmoHandle Handle;
        public readonly Tick Tick;

        public GizmoHit(GizmoHandle handle, Tick tick)
        {
            Handle = handle;
            Tick = tick;
            CurveId = handle.CurveId;
            Kind = handle.Kind;
            Origin = handle.Origin;
            Direction = tick.Direction;
        }

        public override string Note
        {
            get
            {
                if (Handle.Mode != WizardMode.Drain) return null;
                return "Drain mode, slope " +
                       (Math.Abs(Handle.SlopeK) * 100.0).ToString("0.##", CultureInfo.InvariantCulture) + "%" +
                       (Handle.SlopeInherited ? " (from the pipe)" : " (default)");
            }
        }

        public override bool IsSameAs(PickTarget other)
        {
            GizmoHit h = other as GizmoHit;
            return h != null && h.Handle == Handle && h.Tick == Tick;
        }
    }
}
