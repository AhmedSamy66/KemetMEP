using System;
using Autodesk.Revit.DB;
using MepWizard.Config;
using MepWizard.Core;

namespace MepWizard.Branch
{
    /// <summary>Draws the ring + lines around the element and the preview while choosing the length.</summary>
    internal sealed class BranchServer : ToolServerBase
    {
        public static readonly Guid Id = new Guid("4efd94ad-e3ab-4f56-9e08-2ec0dc2202bf");

        private const int RingSegments = 64;

        protected override ToolBase Tool { get { return BranchTool.Instance; } }
        protected override Guid ServerId { get { return Id; } }
        protected override string ServerName { get { return "MEP Wizard - Branch Gizmo"; } }
        protected override string ServerVendor { get { return "MEPW"; } }
        protected override string ServerDescription
        {
            get { return "Radial gizmo on a pipe, duct or cable tray for creating branches."; }
        }

        public override Outline GetBoundingBox(View view)
        {
            BranchTool tool = BranchTool.Instance;
            BranchHandle h = tool.Handle;
            if (h == null) return EmptyBox();

            double m = Math.Max(h.OuterReach * 1.5, 5.0);
            XYZ o = h.Origin;
            double minX = o.X - m, minY = o.Y - m, minZ = o.Z - m;
            double maxX = o.X + m, maxY = o.Y + m, maxZ = o.Z + m;

            LengthSession s = tool.Session;
            if (s != null)
            {
                XYZ e = s.EndPoint;
                minX = Math.Min(minX, e.X - 2.0); maxX = Math.Max(maxX, e.X + 2.0);
                minY = Math.Min(minY, e.Y - 2.0); maxY = Math.Max(maxY, e.Y + 2.0);
                minZ = Math.Min(minZ, e.Z - 2.0); maxZ = Math.Max(maxZ, e.Z + 2.0);
            }
            return new Outline(new XYZ(minX, minY, minZ), new XYZ(maxX, maxY, maxZ));
        }

        protected override DrawBatch BuildFrame(View view)
        {
            BranchTool tool = BranchTool.Instance;
            BranchHandle handle;
            lock (tool.Sync) { handle = tool.Handle; }
            if (handle == null) return null;

            BranchHit hover = tool.Hover as BranchHit;
            LengthSession session = tool.Session;

            CameraSnapshot cam = tool.BeginRender(view);   // also refreshes the camera used by hover and rays
            if (cam == null) return null;

            UpdateRadius(handle, cam);

            var batch = new DrawBatch();
            BranchHit chosen = session != null ? session.Target as BranchHit : null;
            if (chosen != null)
            {
                // while choosing the length: the chosen line is highlighted + preview of the new element
                AddHandle(batch, handle, null, chosen.Spoke, cam);
                AddPreview(batch, session, handle, cam);
            }
            else
            {
                AddHandle(batch, handle, hover != null && hover.Handle == handle ? hover.Spoke : null, null, cam);
            }
            return batch;
        }

        // ------------------------------------------------------------ geometry
        /// <summary>Size relative to the element (a bit larger), with a pixel minimum so hovering stays possible.</summary>
        private static void UpdateRadius(BranchHandle h, CameraSnapshot cam)
        {
            double wpp = cam.WorldPerPixel(h.Origin);
            if (wpp <= 0 || double.IsNaN(wpp) || double.IsInfinity(wpp)) return;
            h.UpdateRadius(Math.Max(h.BaseRadius, WizardConfig.Branch.MinRingPx * wpp));
        }

        private static void AddHandle(DrawBatch b, BranchHandle h, Spoke hovered, Spoke selected, CameraSnapshot cam)
        {
            double wpp = cam.WorldPerPixel(h.Origin);
            if (wpp <= 0 || double.IsNaN(wpp) || double.IsInfinity(wpp)) wpp = h.Radius / WizardConfig.Branch.MinRingPx;

            double half = WizardConfig.Branch.LinePx * 0.5 * wpp;
            ColorWithTransparency ring = Theme.BranchLine;   // Appearance > Branch (follows Light / Dark)
            ColorWithTransparency hot = Theme.BranchHover;
            Spoke lit = hovered ?? selected;

            // the circle (in the cross-section plane)
            XYZ prev = null;
            for (int i = 0; i <= RingSegments; i++)
            {
                double a = 2.0 * Math.PI * i / RingSegments;
                XYZ p = h.Origin + (h.U * Math.Cos(a) + h.V * Math.Sin(a)) * h.Radius;
                if (prev != null) b.ThickLine(prev, p, cam, half, ring);
                prev = p;
            }

            // the lines
            foreach (Spoke s in h.Spokes)
            {
                bool isHot = s == lit;
                b.ThickLine(s.Inner, s.Outer, cam, isHot ? half * 1.8 : half, isHot ? hot : ring);
            }

            // marker at the end of the hovered line
            if (hovered != null) b.Diamond(hovered.Outer, cam, 7.0 * wpp, hot);
        }

        /// <summary>Preview line of the new element from the gizmo point to the current end.</summary>
        private static void AddPreview(DrawBatch b, LengthSession s, BranchHandle h, CameraSnapshot cam)
        {
            XYZ o = s.Target.Origin;
            XYZ e = s.EndPoint;
            ColorWithTransparency hc = Theme.BranchHover;

            double wpp = cam.WorldPerPixel(e);
            if (!(wpp > 0) || double.IsInfinity(wpp)) wpp = h.Radius / WizardConfig.Branch.MinRingPx;

            b.ThickLine(o, e, cam, WizardConfig.Branch.LinePx * 0.5 * wpp * 1.8, hc);
            b.Diamond(e, cam, 7.0 * wpp, s.SnappedToElement ? Theme.Snap : hc);
        }
    }
}
