using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Electrical;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.UI;
using MepWizard.Config;

namespace MepWizard.Core
{
    /// <summary>
    /// After a direction is chosen: the mouse (or a typed number) sets the length of the new element, with snapping.
    /// Used by both tools.
    /// </summary>
    internal sealed class LengthSession
    {
        private const double MmPerFt = 304.8;

        public PickTarget Target;
        public double LengthFt;
        public string Typed = "";            // number typed on the keyboard (mm)
        public string SnapText;              // description of the active snap (or null)
        public bool SnappedToElement;

        private readonly List<XYZ> _pts = new List<XYZ>();

        public XYZ EndPoint { get { return Target.Origin + Target.Direction * LengthFt; } }
        public double LengthMm { get { return LengthFt * MmPerFt; } }

        public static LengthSession Begin(UIDocument uidoc, PickTarget target)
        {
            GeneralSettings cfg = WizardConfig.General;
            var s = new LengthSession
            {
                Target = target,
                LengthFt = cfg.DefaultLengthMm / MmPerFt
            };
            if (cfg.SnapToElements) s.CollectPoints(uidoc);
            return s;
        }

        /// <summary>Ends of neighbouring elements in the view that lie close enough to the direction line.</summary>
        private void CollectPoints(UIDocument uidoc)
        {
            try
            {
                View view = uidoc.ActiveGraphicalView;
                if (view == null) return;

                double lateral = WizardConfig.General.ElementSnapLateralM / 0.3048;
                XYZ o = Target.Origin, d = Target.Direction;

                var filter = new ElementMulticlassFilter(new List<Type>
                    { typeof(Pipe), typeof(Duct), typeof(Conduit), typeof(CableTray) });

                foreach (Element el in new FilteredElementCollector(uidoc.Document, view.Id).WherePasses(filter))
                {
                    MEPCurve c = el as MEPCurve;
                    if (c == null || c.Id == Target.CurveId || c.ConnectorManager == null) continue;
                    foreach (Connector cn in c.ConnectorManager.Connectors)
                    {
                        XYZ rel = cn.Origin - o;
                        double tp = rel.DotProduct(d);
                        if ((rel - d * tp).GetLength() > lateral) continue;
                        _pts.Add(cn.Origin);
                    }
                    if (_pts.Count > 5000) break;
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("[MepWizard] CollectPoints: " + ex.Message); }
        }

        /// <summary>Length from the mouse: closest point on the direction line to the mouse ray, plus snapping.</summary>
        public bool UpdateFromMouse(CameraSnapshot cam, double mx, double my, double w, double h)
        {
            GeneralSettings cfg = WizardConfig.General;
            XYZ ro, rd;
            if (!cam.TryRay(mx, my, w, h, out ro, out rd)) return false;

            XYZ o = Target.Origin, dir = Target.Direction;
            XYZ w0 = o - ro;
            double b = dir.DotProduct(rd);
            double dd = dir.DotProduct(w0);
            double e = rd.DotProduct(w0);
            double denom = 1.0 - b * b;
            if (Math.Abs(denom) < 1e-6) return false;      // direction points at the camera

            double t = (b * e - dd) / denom;
            double min = cfg.MinLengthMm / MmPerFt;
            if (t < min) t = min;

            string snap = null;
            bool onElement = false;

            // ---- snap to element ends / elevations
            double pxPerFt = PixelsPerFoot(cam, o, dir, t, w, h);
            if (cfg.SnapToElements && _pts.Count > 0 && pxPerFt > 1e-6)
            {
                double best = cfg.ElementSnapPx / pxPerFt;   // largest allowed difference (feet)
                double bestT = double.NaN;
                string bestTxt = null;

                foreach (XYZ p in _pts)
                {
                    // plane perpendicular to the direction through the other element's end
                    double tp = (p - o).DotProduct(dir);
                    if (tp >= min)
                    {
                        double diff = Math.Abs(tp - t);
                        if (diff < best) { best = diff; bestT = tp; bestTxt = "Aligned with element end"; }
                    }
                    // same elevation (sloped / vertical directions)
                    if (Math.Abs(dir.Z) > 0.1)
                    {
                        double tz = (p.Z - o.Z) / dir.Z;
                        if (tz >= min)
                        {
                            double diff = Math.Abs(tz - t);
                            if (diff < best) { best = diff; bestT = tz; bestTxt = "Same elevation as element end"; }
                        }
                    }
                }
                if (!double.IsNaN(bestT)) { t = bestT; snap = bestTxt; onElement = true; }
            }

            // ---- snap to grid
            if (snap == null && cfg.SnapToGrid && cfg.GridSnapMm > 0)
            {
                double g = cfg.GridSnapMm / MmPerFt;
                t = Math.Round(t / g) * g;
                if (t < min) t = min;
                snap = "Grid " + cfg.GridSnapMm.ToString("0.##", CultureInfo.InvariantCulture) + " mm";
            }

            bool changed = Math.Abs(t - LengthFt) > 1e-5 || snap != SnapText || onElement != SnappedToElement;
            LengthFt = t;
            SnapText = snap;
            SnappedToElement = onElement;
            return changed;
        }

        /// <summary>Length from the typed number (mm).</summary>
        public bool ApplyTyped()
        {
            double mm;
            if (!double.TryParse(Typed, NumberStyles.Float, CultureInfo.InvariantCulture, out mm) || mm <= 0) return false;
            double t = Math.Max(mm, WizardConfig.General.MinLengthMm) / MmPerFt;
            bool changed = Math.Abs(t - LengthFt) > 1e-9 || SnapText != "Typed value";
            LengthFt = t;
            SnapText = "Typed value";
            SnappedToElement = false;
            return changed;
        }

        private static double PixelsPerFoot(CameraSnapshot cam, XYZ o, XYZ dir, double t, double w, double h)
        {
            double x0, y0, x1, y1;
            if (!cam.TryProject(o + dir * t, w, h, out x0, out y0)) return 0;
            if (!cam.TryProject(o + dir * (t + 0.5), w, h, out x1, out y1)) return 0;
            return Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)) / 0.5;
        }
    }
}
