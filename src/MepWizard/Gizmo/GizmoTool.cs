using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using MepWizard.Config;
using MepWizard.Core;

namespace MepWizard.Gizmo
{
    /// <summary>
    /// The Gizmo tool: shows an angle protractor at the free connectors of the selected pipes, ducts, conduits and
    /// cable trays; clicking a tick starts a length session and creates a new element with an elbow.
    /// </summary>
    internal sealed class GizmoTool : ToolBase
    {
        public static readonly GizmoTool Instance = new GizmoTool();

        private GizmoTool() { }

        /// <summary>Ribbon "Gizmo ON / OFF" switch.</summary>
        public bool Enabled = true;

        public List<GizmoHandle> Handles = new List<GizmoHandle>();

        /// <summary>The state at startup comes from the settings (Gizmo page).</summary>
        public override void Initialize() { Enabled = WizardConfig.Gizmo.EnabledAtStartup; }

        public override string Title { get { return "MEP Wizard - Gizmo"; } }
        public override bool Active { get { return Enabled && Handles.Count > 0; } }
        public override string CancelHint { get { return "cancel"; } }

        // ------------------------------------------------------------ handles
        public void SetHandles(List<GizmoHandle> handles)
        {
            lock (Sync) { Handles = Enabled ? handles : new List<GizmoHandle>(); }
            ResetInteraction();
            InteractionEngine.UpdateHooks();
        }

        /// <summary>Rebuilds the handles from the current selection (new mode / settings / switch).</summary>
        public void Rebuild(UIDocument uidoc)
        {
            List<GizmoHandle> handles = (uidoc != null && Enabled)
                ? GizmoBuilder.Build(uidoc.Document, uidoc.Selection.GetElementIds())
                : new List<GizmoHandle>();
            SetHandles(handles);
        }

        public override void OnResumed(UIDocument uidoc) { Rebuild(uidoc); }

        /// <summary>
        /// An element was modified (moved, resized, connected, disconnected...): build the handles again from the selection and
        /// replace the old ones only if something that matters changed, so unrelated changes never disturb the gizmo.
        /// </summary>
        public override void OnDocumentChanged(UIDocument uidoc)
        {
            if (!Enabled || Busy || Session != null) return;   // a length session or a creation in progress is left alone

            List<GizmoHandle> fresh = GizmoBuilder.Build(uidoc.Document, uidoc.Selection.GetElementIds());
            if (!SameHandles(Handles, fresh)) SetHandles(fresh);
        }

        private static bool SameHandles(List<GizmoHandle> a, List<GizmoHandle> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                GizmoHandle x = a[i], y = b[i];
                if (x.CurveId != y.CurveId || x.Kind != y.Kind || x.Mode != y.Mode) return false;
                if (x.SlopeRing != y.SlopeRing || x.HalfSide != y.HalfSide || x.SlopeInherited != y.SlopeInherited) return false;
                if (Math.Abs(x.SizeFt - y.SizeFt) > 1e-9 || Math.Abs(x.SlopeK - y.SlopeK) > 1e-9) return false;
                if (!x.Origin.IsAlmostEqualTo(y.Origin) || !x.Axis.IsAlmostEqualTo(y.Axis) ||
                    !x.RingAxis.IsAlmostEqualTo(y.RingAxis) || !x.U.IsAlmostEqualTo(y.U) || !x.V.IsAlmostEqualTo(y.V)) return false;
            }
            return true;
        }

        // ------------------------------------------------------------ hover
        public override PickTarget FindHover(CameraSnapshot cam, double mx, double my, double w, double h)
        {
            GizmoHandle bestHandle = null;
            Tick bestTick = null;
            double bestDist = WizardConfig.General.PickRadiusPx;

            foreach (GizmoHandle handle in Handles)
            {
                double R = ComputeRadiusFor(handle, cam);   // same size that was drawn in this view
                if (R <= 0) continue;
                foreach (Tick t in handle.Ticks)
                {
                    double sx, sy;
                    if (!cam.TryProject(handle.Origin + t.VisDir * R, w, h, out sx, out sy)) continue;
                    double d = Math.Sqrt((sx - mx) * (sx - mx) + (sy - my) * (sy - my));
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestHandle = handle;
                        bestTick = t;
                    }
                }
            }
            return bestHandle == null ? null : new GizmoHit(bestHandle, bestTick);
        }

        private static double ComputeRadiusFor(GizmoHandle handle, CameraSnapshot cam)
        {
            return GizmoBuilder.ComputeRadius(handle, cam);
        }

        // ------------------------------------------------------------ create
        public override ElementId CreateElement(Document doc, PickTarget target, double lengthFt, out string message)
        {
            return GizmoCreator.Create(doc, (GizmoHit)target, lengthFt, out message);
        }

        public override void AfterCreate(UIDocument uidoc, ElementId newId)
        {
            if (newId != null && WizardConfig.Gizmo.SelectNewElement)
                uidoc.Selection.SetElementIds(new List<ElementId> { newId });   // the selection event rebuilds the gizmo
            else
                Rebuild(uidoc);   // rebuild so the connector that just got connected disappears
            NeedsRefresh = true;
        }
    }
}
