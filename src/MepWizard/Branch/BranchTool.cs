using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using MepWizard.Config;
using MepWizard.Core;

namespace MepWizard.Branch
{
    /// <summary>
    /// The Branch tool: the user picks a point on a pipe / duct / cable tray (BranchCommand), a radial gizmo appears
    /// there, and clicking a line starts a length session that creates a branch with a tee / takeoff.
    /// The tool ends after one branch, on Esc, or on a click away from the lines.
    /// </summary>
    internal sealed class BranchTool : ToolBase
    {
        public static readonly BranchTool Instance = new BranchTool();

        private BranchTool()
        {
            // a size picked in a drop-down of the size bar
            SizeBar.Instance.Chosen += (field, index) =>
            {
                SizeField f = FieldOf(field);
                if (f != null && index >= 0 && index < f.Options.Count) { f.Selected = index; OnFieldChanged(f); }
            };

            // a size typed in the bar: take the closest one
            SizeBar.Instance.Typed += (field, value) =>
            {
                SizeField f = FieldOf(field);
                if (f != null) { f.Selected = f.NearestIndex(value); OnFieldChanged(f); }
            };
        }

        /// <summary>A value of the size bar changed: the slope also changes the directions of the lines.</summary>
        private void OnFieldChanged(SizeField f)
        {
            BranchHandle h = Handle;
            if (f.IsSlope && h != null) { h.ApplySlope(); NeedsRefresh = true; }
        }

        private SizeField FieldOf(int index)
        {
            BranchHandle h = Handle;
            if (h == null || !h.HasSizeChoice || index < 0 || index >= h.SizeFields.Count) return null;
            return h.SizeFields[index];
        }

        public BranchHandle Handle;

        public override string Title { get { return "MEP Wizard - Branch"; } }
        public override bool Active { get { return Handle != null; } }
        public override string CancelHint { get { return "back"; } }
        public override bool CancelOnMiss { get { return true; } }
        public override bool CancelOnEscape { get { return true; } }

        // ------------------------------------------------------------ size wheel
        public override bool WantsSizeKeys
        {
            get { return Handle != null && Handle.HasSizeChoice && WizardConfig.Branch.ShowSizePicker; }
        }

        /// <summary>+ goes up the list (larger), - goes down (smaller), for the Diameter / Width / Height that was used last.</summary>
        public override void ApplySizeKeys()
        {
            // keys typed into the size field (only while no length session runs: a session owns the input queue then)
            if (Session == null)
            {
                InputEvt typed;
                while (TryDequeueInput(out typed)) SizeBar.Instance.Feed(typed);
            }

            int delta = PendingSizeDelta;
            PendingSizeDelta = 0;
            SizeField f = FieldOf(SizeBar.Instance.ActiveIndex);   // the value that was used last (Width or Height)
            if (delta == 0 || f == null) return;

            f.Selected = Math.Max(0, Math.Min(f.Options.Count - 1, f.Selected - delta));
            OnFieldChanged(f);
        }

        /// <summary>The size bar sits at the top of the view and exists only until a direction is chosen (no length session).</summary>
        public override void UpdateOverlay(UIDocument uidoc)
        {
            BranchHandle h = Handle;
            if (h == null || Session != null || !h.HasSizeChoice || !WizardConfig.Branch.ShowSizePicker)
            {
                SizeBar.Instance.Hide();
                return;
            }

            int left, top, right, bottom;
            if (!InteractionEngine.TryGetViewRect(uidoc, out left, out top, out right, out bottom))
            {
                SizeBar.Instance.Hide();
                return;
            }

            SizeBar.Instance.Show(h.BarFields, left, top, right);
        }

        public override void HideOverlay() { SizeBar.Instance.Hide(); }

        /// <summary>Shows the gizmo (or clears it with null) and updates the hooks.</summary>
        public void SetHandle(BranchHandle h)
        {
            lock (Sync) { Handle = h; }
            CancelRequested = false;
            PendingSizeDelta = 0;
            SizeBar.Instance.Hide();   // it comes back on the next idle if the new handle has sizes
            ResetInteraction();
            InteractionEngine.UpdateHooks();
        }

        protected override void OnCancel() { SetHandle(null); }

        // ------------------------------------------------------------ hover
        public override PickTarget FindHover(CameraSnapshot cam, double mx, double my, double w, double h)
        {
            BranchHandle handle = Handle;
            if (handle == null) return null;

            // the line closest to the mouse (screen-space distance from the mouse to the line segment)
            Spoke best = null;
            double bestDist = WizardConfig.General.PickRadiusPx;
            foreach (Spoke s in handle.Spokes)
            {
                double ax, ay, bx, by;
                if (!cam.TryProject(s.Inner, w, h, out ax, out ay)) continue;
                if (!cam.TryProject(s.Outer, w, h, out bx, out by)) continue;
                double d = DistToSegment(mx, my, ax, ay, bx, by);
                if (d < bestDist) { bestDist = d; best = s; }
            }
            return best == null ? null : new BranchHit(handle, best);
        }

        private static double DistToSegment(double px, double py, double ax, double ay, double bx, double by)
        {
            double dx = bx - ax, dy = by - ay;
            double len2 = dx * dx + dy * dy;
            double t = len2 < 1e-9 ? 0.0 : ((px - ax) * dx + (py - ay) * dy) / len2;
            t = Math.Max(0.0, Math.Min(1.0, t));
            double cx = ax + t * dx, cy = ay + t * dy;
            return Math.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
        }

        // ------------------------------------------------------------ create
        public override ElementId CreateElement(Document doc, PickTarget target, double lengthFt, out string message)
        {
            return BranchCreator.Create(doc, (BranchHit)target, lengthFt, out message);
        }

        public override void AfterCreate(UIDocument uidoc, ElementId newId)
        {
            SetHandle(null);   // the tool ends after the branch is created
            if (newId != null && WizardConfig.Branch.SelectNewElement)
                uidoc.Selection.SetElementIds(new List<ElementId> { newId });
        }
    }
}
