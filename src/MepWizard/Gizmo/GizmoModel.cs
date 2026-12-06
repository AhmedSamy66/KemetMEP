using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.Revit.DB;
using MepWizard.Config;
using MepWizard.Core;

namespace MepWizard.Gizmo
{
    internal sealed class Tick
    {
        public XYZ Direction;   // actual direction of the new element (includes the slope in Drain mode)
        public XYZ VisDir;      // where the tick sits on the drawn ring (without the slope)
        public int Ring;        // 0 = cross-section circle, 1 = vertical half circle, 2 = horizontal half circle
        public double AngleDeg;
    }

    /// <summary>The gizmo at one free connector.</summary>
    internal sealed class GizmoHandle
    {
        /// <summary>The horizontal half ring of the Drain frame (the slope ring of every non-vertical pipe).</summary>
        public const int HorizontalRing = 2;

        /// <summary>
        /// In Drain mode this is the ring whose ticks carry the slope: the horizontal half ring for ordinary pipes,
        /// and the cross-section circle (ring 0) for a vertical pipe, whose cross section is already horizontal.
        /// </summary>
        public int SlopeRing = HorizontalRing;

        /// <summary>
        /// Drain mode + "Respect the drain slope": which half of the gizmo is shown. +1 = the upper half (connector at the
        /// high end of a sloped pipe), -1 = the lower half (connector at the low end), 0 = everything (Normal mode, vertical
        /// pipes, flat pipes). The slope ring (green) is never cut; ring 0 is cut to a half circle and ring 1 to a quarter.
        /// </summary>
        public int HalfSide = 0;

        public ElementId CurveId;   // the Pipe / Duct / Conduit / CableTray that owns the connector
        public MepKind Kind;
        public WizardMode Mode = WizardMode.Normal;
        public double SlopeK;       // signed rise/run (Drain only): negative = branch goes down, positive = goes up
        public bool SlopeInherited; // Drain only: the slope comes from a pipe on the same run (otherwise it is the default from the settings)
        public XYZ Origin;          // connector location
        public XYZ Axis;            // connector direction pointing out (W) - used for the "parallel to the element" test
        public XYZ RingAxis;        // axis of the rings: Normal = Axis | Drain = pipe direction in plan (horizontal)
        public XYZ U, V;            // Normal: two axes in the cross section | Drain: U horizontal and perpendicular to the pipe, V = true Z
        public double SizeFt;       // connector size (largest dimension)
        public double Radius = 1.0; // last radius used for drawing (bounding box only; the real size is computed per view)
        public List<Tick> Ticks = new List<Tick>();

        /// <summary>
        /// ring 0: full circle perpendicular to RingAxis (contains U and V).
        /// ring 1 and 2: half circle in a plane that contains RingAxis, on the free side only.
        /// ring 1 = (V, RingAxis), ring 2 = (U, RingAxis) which carries the slope in Drain mode (see <see cref="SlopeRing"/>).
        /// direction = a*cos(t) + b*sin(t), t from startDeg to startDeg+sweepDeg.
        /// </summary>
        public void GetRing(int ring, out XYZ a, out XYZ b, out double startDeg, out double sweepDeg)
        {
            startDeg = 0;
            if (ring == 0)
            {
                a = U; b = V; sweepDeg = 360;
                if (HalfSide > 0) sweepDeg = 180;                        // upper half: V component >= 0
                else if (HalfSide < 0) { startDeg = 180; sweepDeg = 180; }   // lower half
            }
            else if (ring == 1)
            {
                a = V; b = RingAxis; sweepDeg = 180;
                if (HalfSide > 0) sweepDeg = 90;                         // upper quarter: from V (up) to RingAxis
                else if (HalfSide < 0) { startDeg = 90; sweepDeg = 90; } // lower quarter: from RingAxis to -V
            }
            else { a = U; b = RingAxis; sweepDeg = 180; }
        }

        /// <summary>Real direction of a tick: in Drain mode the horizontal ring gets a fixed slope.</summary>
        public XYZ EffectiveDirection(int ring, XYZ ringDir)
        {
            if (Mode == WizardMode.Drain && ring == SlopeRing)
                return (ringDir + XYZ.BasisZ * SlopeK).Normalize();
            return ringDir;
        }

        /// <summary>Allowed ticks (used both when building ticks and when drawing so they always match).</summary>
        public bool IsTickAllowed(int ring, XYZ ringDir, XYZ effectiveDir)
        {
            // direction parallel to the element itself (no elbow possible there)
            if (Math.Abs(effectiveDir.DotProduct(Axis)) > 0.9999) return false;
            // Drain: horizontal directions come from the (sloped) horizontal ring only, not from the vertical circles
            if (Mode == WizardMode.Drain && ring != SlopeRing && Math.Abs(ringDir.Z) < 1e-6) return false;
            // "Respect the drain slope": only the side the pipe slopes towards (same cut as the arcs in GetRing)
            if (HalfSide != 0 && ring != SlopeRing && ringDir.Z * HalfSide <= 0) return false;
            return true;
        }
    }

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
