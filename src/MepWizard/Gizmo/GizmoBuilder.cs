using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using MepWizard.Config;
using MepWizard.Core;

namespace MepWizard.Gizmo
{
    internal static class GizmoBuilder
    {
        /// <summary>
        /// Gizmo radius (feet) from the camera: constant size on screen in pixels, with a minimum relative to the
        /// connector size. Returns -1 when the camera is not valid.
        /// </summary>
        public static double ComputeRadius(GizmoHandle h, CameraSnapshot cam)
        {
            double wpp = cam.WorldPerPixel(h.Origin);
            if (wpp <= 0 || double.IsNaN(wpp) || double.IsInfinity(wpp)) return -1;
            return Math.Max(WizardConfig.Gizmo.GizmoRadiusPx * wpp, h.SizeFt * 1.2);
        }

        public static double RingStepDeg { get { return WizardConfig.Gizmo.AngleStepDeg; } }
        public static double MajorStepDeg { get { return WizardConfig.Gizmo.MajorStepDeg; } }

        /// <summary>Largest dimension of the connector (gives the minimum gizmo radius).</summary>
        private static double ConnectorSize(Connector c)
        {
            try
            {
                if (c.Shape == ConnectorProfileType.Round) return c.Radius * 2.0;
                return Math.Max(c.Width, c.Height);   // rectangular / oval
            }
            catch { return 0.5; }
        }

        /// <summary>A pipe whose axis has less than this horizontal part (unit vector) counts as vertical.</summary>
        private const double VerticalPlanEps = 1e-3;

        public static List<GizmoHandle> Build(Document doc, ICollection<ElementId> ids)
        {
            var list = new List<GizmoHandle>();
            if (doc == null || ids == null || !GizmoTool.Instance.Enabled) return list;

            // The Gizmo is for one element at a time: with several elements selected it would put a gizmo on every free end.
            if (ids.Count != 1) return list;

            foreach (ElementId id in ids)
            {
                Element el = doc.GetElement(id);
                MepKind? kind = MepElements.KindOf(el);
                MEPCurve curve = el as MEPCurve;
                if (kind == null || curve == null) continue;

                ConnectorManager cm = curve.ConnectorManager;
                if (cm == null) continue;

                // Drain slope (pipes): inherited from the nearest pipe on the same run that has a real drain slope; the value
                // in the settings is only the default for when there is none. Found once per element, only if it is needed.
                bool slopeKnown = false, slopeInherited = false;
                double slopePercent = WizardConfig.Gizmo.DefaultDrainSlopePercent;

                foreach (Connector c in cm.Connectors)
                {
                    // free end connectors only
                    if (c.ConnectorType != ConnectorType.End) continue;
                    if (c.IsConnected) continue;

                    double size = ConnectorSize(c);

                    XYZ w = c.CoordinateSystem.BasisZ.Normalize();
                    // Drain mode is for pipes only. The branch goes down when the connector is at the low end
                    // (W points down) and up at the high end, so the flow always runs towards the pipe.
                    bool drain = WizardState.Mode == WizardMode.Drain && kind.Value == MepKind.Pipe;
                    if (drain && !slopeKnown)
                    {
                        slopeKnown = true;
                        double? fromRun = DrainSlope.Inherit(curve);
                        if (fromRun.HasValue) { slopePercent = fromRun.Value; slopeInherited = true; }
                    }
                    double slope = slopePercent / 100.0;
                    double slopeK = drain ? (w.Z > 1e-4 ? slope : -slope) : 0.0;
                    XYZ u, v, ringAxis = w;
                    int slopeRing = GizmoHandle.HorizontalRing;
                    int halfSide = 0;
                    XYZ plan = new XYZ(w.X, w.Y, 0);
                    if (drain && plan.GetLength() >= VerticalPlanEps)
                    {
                        // true elevation frame: RingAxis = pipe direction in plan, V = true Z, U horizontal and perpendicular
                        ringAxis = plan.Normalize();
                        v = XYZ.BasisZ;
                        u = v.CrossProduct(ringAxis).Normalize();

                        // Respect the drain slope: show only the half of the gizmo on the side the pipe slopes towards.
                        // A flat pipe has no slope direction, so it keeps the whole gizmo (and so does a vertical pipe,
                        // which takes the other branch below).
                        if (WizardConfig.Gizmo.RespectDrainSlope && Math.Abs(w.Z) > 1e-4)
                            halfSide = w.Z > 0 ? 1 : -1;
                    }
                    else
                    {
                        // Normal mode, and Drain mode on a vertical pipe: the frame follows the cross section
                        // (V up = world Z projected on the cross section, U horizontal; on a vertical element the
                        // horizontal reference comes from the nearest non-vertical element of the run).
                        // On a vertical pipe the cross section is horizontal, so the Drain slope goes on the
                        // cross-section circle (ring 0).
                        MepFrames.CrossSection(curve, w, out u, out v);
                        if (drain) slopeRing = 0;
                    }

                    var h = new GizmoHandle
                    {
                        CurveId = id,
                        Kind = kind.Value,
                        Mode = drain ? WizardMode.Drain : WizardMode.Normal,
                        SlopeK = slopeK,
                        Origin = c.Origin,
                        Axis = w,
                        RingAxis = ringAxis,
                        U = u,
                        V = v,
                        SlopeRing = slopeRing,
                        HalfSide = halfSide,
                        SlopeInherited = drain && slopeInherited,
                        SizeFt = size,
                        Radius = Math.Max(0.5, size * 1.2)
                    };
                    BuildTicks(h);

                    list.Add(h);
                }
            }
            return list;
        }

        private static void BuildTicks(GizmoHandle h)
        {
            double step = RingStepDeg;
            var seen = new HashSet<(long, long, long)>();

            // in Drain mode start with the slope ring so duplicate directions are credited to it
            int[] order = h.Mode == WizardMode.Drain
                ? new[] { h.SlopeRing, (h.SlopeRing + 1) % 3, (h.SlopeRing + 2) % 3 }
                : new[] { 0, 1, 2 };

            foreach (int ring in order)
            {
                XYZ u, v; double start, sweep;
                h.GetRing(ring, out u, out v, out start, out sweep);

                int steps = (int)Math.Round(sweep / step);
                int count = sweep >= 359.999 ? steps : steps + 1;   // a half circle needs the last tick too

                for (int i = 0; i < count; i++)
                {
                    double a = start + i * step;
                    double r = a * Math.PI / 180.0;
                    XYZ ringDir = (u * Math.Cos(r) + v * Math.Sin(r)).Normalize();
                    XYZ eff = h.EffectiveDirection(ring, ringDir);
                    if (!h.IsTickAllowed(ring, ringDir, eff)) continue;

                    var key = ((long)Math.Round(eff.X * 1e4), (long)Math.Round(eff.Y * 1e4), (long)Math.Round(eff.Z * 1e4));
                    if (!seen.Add(key)) continue;   // same direction already exists on another ring

                    h.Ticks.Add(new Tick
                    {
                        Direction = eff,
                        VisDir = ringDir,
                        Ring = ring,
                        AngleDeg = a
                    });
                }
            }
        }
    }
}
