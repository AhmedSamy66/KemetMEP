using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using MepWizard.Core;

namespace MepWizard.Gizmo
{
    /// <summary>Draws the rings and ticks at the free connectors (DirectContext3D server).</summary>
    internal sealed class GizmoServer : ToolServerBase
    {
        public static readonly Guid Id = new Guid("cc0ae7a0-ea2f-4508-b510-1d1b4fcd3071");

        protected override ToolBase Tool { get { return GizmoTool.Instance; } }
        protected override Guid ServerId { get { return Id; } }
        protected override string ServerName { get { return "MEP Wizard - Connector Gizmo"; } }
        protected override string ServerVendor { get { return "MEPW"; } }
        protected override string ServerDescription
        {
            get { return "Angle gizmo at free connectors of pipes, ducts, conduits and cable trays."; }
        }

        public override Outline GetBoundingBox(View view)
        {
            GizmoTool tool = GizmoTool.Instance;
            List<GizmoHandle> hs;
            lock (tool.Sync) { hs = tool.Handles; }
            if (hs.Count == 0) return EmptyBox();

            double minX = double.MaxValue, minY = double.MaxValue, minZ = double.MaxValue;
            double maxX = double.MinValue, maxY = double.MinValue, maxZ = double.MinValue;
            Action<XYZ, double> grow = (p, m) =>
            {
                minX = Math.Min(minX, p.X - m); maxX = Math.Max(maxX, p.X + m);
                minY = Math.Min(minY, p.Y - m); maxY = Math.Max(maxY, p.Y + m);
                minZ = Math.Min(minZ, p.Z - m); maxZ = Math.Max(maxZ, p.Z + m);
            };
            foreach (GizmoHandle h in hs) grow(h.Origin, Math.Max(h.Radius * 2.0, 5.0));
            LengthSession s = tool.Session;
            if (s != null) grow(s.EndPoint, 2.0);

            return new Outline(new XYZ(minX, minY, minZ), new XYZ(maxX, maxY, maxZ));
        }

        protected override DrawBatch BuildFrame(View view)
        {
            GizmoTool tool = GizmoTool.Instance;
            List<GizmoHandle> handles;
            lock (tool.Sync) { handles = tool.Handles; }
            GizmoHit hover = tool.Hover as GizmoHit;
            LengthSession session = tool.Session;
            if (handles.Count == 0) return null;

            CameraSnapshot cam = tool.BeginRender(view);
            if (cam == null) return null;   // transitional frame: skipped, a redraw was requested

            var batch = new DrawBatch();
            bool skipped = false;

            GizmoHit chosen = session != null ? session.Target as GizmoHit : null;
            if (chosen != null)
            {
                // while choosing the length: only the chosen connector's gizmo + the preview
                double rs = GizmoBuilder.ComputeRadius(chosen.Handle, cam);
                if (rs > 0)
                {
                    chosen.Handle.Radius = rs;
                    AddHandle(batch, chosen.Handle, rs, null, chosen.Tick, cam);
                    AddPreview(batch, session, chosen, cam);
                }
                else skipped = true;
            }
            else
            {
                foreach (GizmoHandle h in handles)
                {
                    // the size is computed per view from its own camera; if the camera is not valid yet, skip and redraw
                    double r = GizmoBuilder.ComputeRadius(h, cam);
                    if (r <= 0) { skipped = true; continue; }
                    h.Radius = r;
                    AddHandle(batch, h, r, hover != null && hover.Handle == h ? hover.Tick : null, null, cam);
                }
            }

            if (skipped) tool.RequestRedrawRetry();
            return batch;
        }

        // ------------------------------------------------------------ geometry
        private static void AddHandle(DrawBatch b, GizmoHandle h, double R, Tick hovered, Tick selected, CameraSnapshot cam)
        {
            XYZ o = h.Origin;

            double step = GizmoBuilder.RingStepDeg;
            double major = GizmoBuilder.MajorStepDeg;

            for (int ring = 0; ring < 3; ring++)
            {
                XYZ u, v; double start, sweep;
                h.GetRing(ring, out u, out v, out start, out sweep);
                ColorWithTransparency col = Theme.Ring[ring];

                // arc / circle
                int seg = Math.Max(8, (int)(sweep / 5.0));
                XYZ prev = null;
                for (int i = 0; i <= seg; i++)
                {
                    double a = (start + sweep * i / seg) * Math.PI / 180.0;
                    XYZ p = o + (u * Math.Cos(a) + v * Math.Sin(a)) * R;
                    if (prev != null) b.Line(prev, p, col);
                    prev = p;
                }

                // ticks (like a protractor)
                int steps = (int)Math.Round(sweep / step);
                int count = sweep >= 359.999 ? steps : steps + 1;
                for (int i = 0; i < count; i++)
                {
                    double deg = start + i * step;
                    double r = deg * Math.PI / 180.0;
                    XYZ dir = u * Math.Cos(r) + v * Math.Sin(r);
                    if (!h.IsTickAllowed(ring, dir, h.EffectiveDirection(ring, dir))) continue;   // same rules as the hover

                    bool isMajor = Math.Abs(deg % major) < 1e-6;
                    double inner = isMajor ? 0.80 : 0.90;
                    b.Line(o + dir * (R * inner), o + dir * R, col);
                }
            }

            // hover (or the tick chosen in a length session): direction line + prominent tick in a colour close to its ring
            Tick t = hovered ?? selected;
            if (t != null)
            {
                ColorWithTransparency hc = Theme.Hover[t.Ring];
                XYZ d = t.Direction;    // real direction (includes the slope in Drain mode)
                XYZ vis = t.VisDir;     // where the tick sits on the drawn ring
                if (hovered != null) b.Line(o, o + d * (R * 1.6), hc);
                b.Line(o + vis * (R * 0.70), o + vis * R, hc);
                b.Diamond(o + vis * R, cam, R * 0.07, hc);
            }
        }

        /// <summary>Preview line of the new element from the connector to the current end.</summary>
        private static void AddPreview(DrawBatch b, LengthSession s, GizmoHit hit, CameraSnapshot cam)
        {
            XYZ o = s.Target.Origin;
            XYZ e = s.EndPoint;
            ColorWithTransparency hc = Theme.Hover[hit.Tick.Ring];
            b.Line(o, e, hc);

            double wpp = cam.WorldPerPixel(e);
            double size = (wpp > 0 && !double.IsInfinity(wpp)) ? 7.0 * wpp : hit.Handle.Radius * 0.07;
            b.Diamond(e, cam, size, s.SnappedToElement ? Theme.Snap : hc);
        }
    }
}
