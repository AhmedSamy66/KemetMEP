using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using MepWizard.Config;
using MepWizard.Core;

namespace MepWizard.Branch
{
    internal static class BranchBuilder
    {
        /// <summary>Drain only applies to pipes that are close to horizontal (|axis.Z| below this = within 30 deg of horizontal).</summary>
        private const double DrainMaxAxisZ = 0.5;
        /// <summary>Below this |axis.Z| the pipe counts as flat (no "slope up" side exists).</summary>
        private const double FlatEps = 1e-5;
        /// <summary>|axis.Z| above this counts as a vertical pipe (same threshold as MepFrames).</summary>
        private const double VerticalAxisZ = 0.999;

        /// <summary>Branch supports pipes, ducts and cable trays (not conduits yet).</summary>
        public static MepKind? GetKind(Element e)
        {
            MepKind? kind = MepElements.KindOf(e);
            if (kind == MepKind.Conduit) return null;
            return kind;
        }

        /// <summary>
        /// Available directions per family (angle from U, degrees):
        /// Pipe = all 8 | Duct = the 4 main ones | CableTray = the two horizontal ones (+-U, U is always horizontal).
        /// </summary>
        private static double[] AnglesFor(MepKind kind)
        {
            switch (kind)
            {
                case MepKind.Pipe: return new double[] { 0, 45, 90, 135, 180, 225, 270, 315 };
                case MepKind.Duct: return new double[] { 0, 90, 180, 270 };
                default: return new double[] { 0, 180 };
            }
        }

        /// <summary>
        /// Builds the gizmo at the pick point (a point on the element surface straight from Revit).
        /// Origin = perpendicular projection of that point on the axis, so the gizmo plane goes exactly through it.
        /// </summary>
        public static BranchHandle Build(MEPCurve curve, MepKind kind, XYZ pickPoint)
        {
            var line = (curve.Location as LocationCurve)?.Curve as Line;
            if (line == null) return null;

            IntersectionResult ir = line.Project(pickPoint);
            XYZ origin = ir != null ? ir.XYZPoint : line.Evaluate(0.5, true);
            XYZ axis = line.Direction.Normalize();

            // same frame as the Gizmo tool in Normal mode: V up (world Z projected on the cross section), U horizontal;
            // on a vertical element the horizontal reference comes from the nearest non-vertical element of the run
            XYZ u, v;
            MepFrames.CrossSection(curve, axis, out u, out v);

            double radius, size;
            MeasureElement(curve, out radius, out size);

            var handle = new BranchHandle
            {
                CurveId = curve.Id,
                Kind = kind,
                Origin = origin,
                Axis = axis,
                U = u,
                V = v,
                ElementRadius = radius,
                ElementSize = size
            };
            if (WizardConfig.Branch.ShowSizePicker)
            {
                // sizes for the size bar: pipe = same or smaller, duct and cable tray = all sizes
                List<SizeField> fields = SizeLists.For(curve, kind);
                if (fields != null)
                {
                    handle.SizeFields = fields;
                    handle.BarFields = fields.ToArray();   // SizeField[] is usable as SizeBarField[]
                }
            }

            handle.BaseRadius = radius * WizardConfig.Branch.RingScale;
            handle.Radius = handle.BaseRadius;                       // the server adjusts it to the zoom
            handle.SpokeLength = size * WizardConfig.Branch.SpokeLengthDiameters;

            // Drain mode: pipes only, and only when the pipe is close to horizontal
            bool drain = WizardState.Mode == WizardMode.Drain && kind == MepKind.Pipe &&
                         Math.Abs(axis.Z) < DrainMaxAxisZ;
            double slope = WizardConfig.Branch.DefaultDrainSlopePercent / 100.0;

            // Drain: 6 base lines (two vertical, two sloped horizontal, two upper diagonals).
            // The lower diagonals (225 and 315 deg) are removed.
            double[] angles = drain ? new double[] { 0, 45, 90, 135, 180, 270 } : AnglesFor(kind);

            // Drain mode on a vertical pipe (a stack): the 8 directions around it are horizontal with the drain slope,
            // and each one gets a twin tilted 45 deg upwards (16 lines in total)
            bool verticalDrain = WizardState.Mode == WizardMode.Drain && kind == MepKind.Pipe &&
                                 Math.Abs(axis.Z) > VerticalAxisZ;

            foreach (double deg in angles)
            {
                double r = deg * Math.PI / 180.0;
                XYZ dir = (u * Math.Cos(r) + v * Math.Sin(r)).Normalize();
                double slopeK = 0.0;
                XYZ flatDirection = null;   // set for the lines that take the slope (so it can be changed in the size bar)

                if (drain)
                {
                    if (deg == 90.0) dir = XYZ.BasisZ;                       // truly vertical (not perpendicular to the pipe)
                    else if (deg == 270.0) dir = XYZ.BasisZ.Negate();
                    else if (deg == 0.0 || deg == 180.0)
                    {
                        // horizontal (+-U) with slope: rises with distance, i.e. falls towards the main pipe
                        slopeK = slope;
                        flatDirection = dir;
                        dir = (dir + XYZ.BasisZ * slope).Normalize();
                    }
                    // upper diagonals (45 and 135 deg): unchanged
                }
                else if (verticalDrain)
                {
                    // horizontal with slope: it rises with distance, i.e. falls towards the stack
                    XYZ flatDir = new XYZ(dir.X, dir.Y, 0.0);
                    if (flatDir.GetLength() > 1e-6)
                    {
                        slopeK = slope;
                        flatDirection = flatDir.Normalize();
                        dir = (flatDirection + XYZ.BasisZ * slope).Normalize();
                    }
                }

                AddSpoke(handle, deg, dir, slopeK, flatDirection);
            }

            // the twins: the same 8 directions tilted 45 deg upwards (a wye coming in from above), no slope
            if (verticalDrain)
            {
                foreach (double deg in angles)
                {
                    double r = deg * Math.PI / 180.0;
                    XYZ around = u * Math.Cos(r) + v * Math.Sin(r);
                    XYZ flat = new XYZ(around.X, around.Y, 0.0);
                    if (flat.GetLength() < 1e-6) continue;
                    AddSpoke(handle, deg, (flat.Normalize() + XYZ.BasisZ).Normalize(), 0.0);   // 45 deg above horizontal
                }
            }

            // The 5 lines that depend on the slope direction exist only when the pipe has a slope (flat pipe: none)
            if (drain && Math.Abs(axis.Z) > FlatEps)
                AddDrainExtras(handle, axis, u, v, slope);

            // Drain mode: the slope of the sloped lines can be chosen in the size bar (the settings value is the default)
            if (WizardConfig.Branch.ShowSizePicker && handle.Spokes.Exists(sp => sp.FlatDirection != null))
            {
                SizeField slopeField = SizeLists.SlopeField(curve.Document, WizardConfig.Branch.DefaultDrainSlopePercent);
                if (slopeField != null)
                {
                    if (handle.SizeFields == null) handle.SizeFields = new List<SizeField>();
                    handle.SizeFields.Add(slopeField);
                    handle.BarFields = handle.SizeFields.ToArray();
                }
            }

            return handle;
        }

        private static void AddSpoke(BranchHandle h, double deg, XYZ dir, double slopeK, XYZ flatDirection = null)
        {
            var s = new Spoke { AngleDeg = deg, Direction = dir, SlopeK = slopeK, FlatDirection = flatDirection };
            h.Place(s);
            h.Spokes.Add(s);
        }

        /// <summary>
        /// Extra Drain lines (slope-up side only, i.e. the higher end of the pipe), at the exact nominal angles:
        /// - 2 "red": the main horizontal (+-U with slope) turned 45 deg around Z towards the slope-up side (slope kept).
        /// - 2 "magenta": the upper diagonal turned 45 deg around Z (one on each side).
        /// - 1 "cyan": the upper diagonal turned 90 deg around Z (both sides coincide).
        /// The horizontal directions are built explicitly (from U and the slope-up direction) so the turn is exactly
        /// 45 / 90 deg in plan, and the line elevation (slope or 45 deg up) is preserved. The actual connection angle
        /// to the pipe is handled by BranchCreator.
        /// </summary>
        private static void AddDrainExtras(BranchHandle h, XYZ axis, XYZ u, XYZ v, double slope)
        {
            // slope-up direction in plan (axis points up when Z is positive = the curve end is the higher one)
            XYZ m = axis.Z > 0 ? axis : axis.Negate();
            XYZ aUp = new XYZ(m.X, m.Y, 0.0).Normalize();
            double phi = Math.Asin(Math.Max(-1.0, Math.Min(1.0, m.Z)));

            // red
            foreach (double sU in new double[] { 1.0, -1.0 })
            {
                XYZ h45 = (u * sU + aUp).Normalize();                       // horizontal 45 deg to the pipe, slope-up side
                AddSpoke(h, sU > 0 ? 0.0 : 180.0, (h45 + XYZ.BasisZ * slope).Normalize(), slope, h45);
            }

            // magenta
            XYZ dRef = (u + v).Normalize();
            double hLen = Math.Sqrt(dRef.X * dRef.X + dRef.Y * dRef.Y);     // its horizontal part
            double zc = dRef.Z;                                              // and its vertical part (45 deg up)

            foreach (double sU in new double[] { 1.0, -1.0 })
            {
                XYZ h45 = (u * sU + aUp).Normalize();
                AddSpoke(h, sU > 0 ? 45.0 : 135.0, (h45 * hLen + XYZ.BasisZ * zc).Normalize(), 0.0);
            }

            // cyan
            double elev = Math.PI / 4.0 + phi;
            AddSpoke(h, 45.0, (aUp * Math.Cos(elev) + XYZ.BasisZ * Math.Sin(elev)).Normalize(), 0.0);
        }

        /// <summary>
        /// radius: round = outer radius (pipes) | rectangular = radius of the circle around the section.
        /// size: diameter (round) or largest dimension (rectangular).
        /// </summary>
        private static void MeasureElement(MEPCurve c, out double radius, out double size)
        {
            radius = 0.25;
            size = 0.5;
            try
            {
                foreach (Connector cn in c.ConnectorManager.Connectors)
                {
                    if (cn.Shape == ConnectorProfileType.Round)
                    {
                        double r = cn.Radius;
                        if (c is Pipe)
                        {
                            Parameter od = c.get_Parameter(BuiltInParameter.RBS_PIPE_OUTER_DIAMETER);
                            if (od != null && od.HasValue && od.AsDouble() > 1e-6) r = od.AsDouble() * 0.5;
                        }
                        radius = r;
                        size = r * 2.0;
                    }
                    else
                    {
                        radius = 0.5 * Math.Sqrt(cn.Width * cn.Width + cn.Height * cn.Height);
                        size = Math.Max(cn.Width, cn.Height);
                    }
                    return;
                }
            }
            catch { }
        }
    }
}
