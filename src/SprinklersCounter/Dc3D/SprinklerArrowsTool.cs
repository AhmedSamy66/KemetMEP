using System;
using System.Collections.Generic;
using System.Diagnostics;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Kemet.Dc3D;
using SprinklersCounter.Models;
using SprinklersCounter.Services;
using KemetKit;

namespace SprinklersCounter.Dc3D
{
    /// <summary>
    /// The interaction of the Sprinklers counter: two direction arrows are shown beside the picked pipe, the arrow under the mouse is highlighted,
    /// and a click on one counts the sprinklers in that direction. State = the arrows' anchor on the pipe (<see cref="PipeArrowsState"/>);
    /// the picture is drawn by <see cref="SprinklerArrowsServer"/>. Esc or a click on empty space removes the arrows.
    /// </summary>
    internal sealed class SprinklerArrowsTool : Dc3DTool
    {
        public static readonly SprinklerArrowsTool Instance = new SprinklerArrowsTool();

        private const string ToolTitle = "Sprinklers counter";

        private PipeArrowsState _state;   // shared with the server: only read / written under Sync

        private SprinklerArrowsTool()
        {
        }

        public override string Title { get { return ToolTitle; } }
        public override bool Active { get { lock (Sync) { return _state != null; } } }
        public override bool CancelOnEscape { get { return true; } }
        public override bool CancelOnMiss { get { return true; } }

        /// <summary>The arrows' state, read under the lock (null when no arrows are shown).</summary>
        public PipeArrowsState CurrentState
        {
            get { lock (Sync) { return _state; } }
        }

        // ------------------------------------------------------------ state
        /// <summary>Shows the arrows (from the ribbon command after the pipe was picked, or from "Count another").</summary>
        public void ShowArrows(PipeArrowsState state)
        {
            lock (Sync) { _state = state; }
            ResetInteraction();            // drop hover / click, request the first draw
            Dc3DEngine.UpdateHooks();      // the hooks exist only while the tool has something to show
        }

        /// <summary>Removes the arrows and ends the tool.</summary>
        public void Clear()
        {
            lock (Sync) { _state = null; }
            ResetInteraction();
            Dc3DEngine.UpdateHooks();
        }

        protected override void OnCancel()
        {
            Clear();
        }

        // ------------------------------------------------------------ Idling callbacks
        public override void OnIdle(UIDocument uidoc)
        {
            PipeArrowsState state = CurrentState;
            if (state == null || uidoc == null) return;

            // the arrows belong to one view: leaving it ends the tool
            if (uidoc.ActiveView.Id != state.ViewId) Clear();
        }

        public override void OnDocumentChanged(UIDocument uidoc)
        {
            PipeArrowsState state = CurrentState;
            if (state == null || uidoc == null) return;

            PipeArrowsState fresh = state.Refresh(uidoc.Document);   // the pipe may have moved or been deleted
            if (fresh == null)
            {
                Clear();
                return;
            }

            lock (Sync) { _state = fresh; }
            NeedsRefresh = true;
        }

        // ------------------------------------------------------------ hover
        public override Dc3DHit FindHover(CameraSnapshot cam, double mx, double my, double w, double h)
        {
            PipeArrowsState state = CurrentState;
            if (state == null) return null;

            ArrowLayout layout = ArrowLayout.Compute(cam, state);
            if (layout == null) return null;

            var shapes = new List<ScreenShape>
            {
                new SegmentShape(layout.StartTail, layout.StartTip) { RadiusPx = ArrowLayout.PickRadiusPx, Tag = PipeEnd.Start },
                new SegmentShape(layout.EndTail, layout.EndTip) { RadiusPx = ArrowLayout.PickRadiusPx, Tag = PipeEnd.End }
            };

            ScreenShape best = ScreenHits.FindNearest(shapes, cam, mx, my, w, h);
            return best == null ? null : new ArrowHit((PipeEnd)best.Tag, best);
        }

        // ------------------------------------------------------------ click
        /// <summary>Runs in Idling, so the whole Revit API is available: count, show the result, and act on what the user chose.</summary>
        public override void OnClick(UIDocument uidoc, Dc3DHit hit)
        {
            ArrowHit arrow = hit as ArrowHit;
            PipeArrowsState state = CurrentState;
            if (arrow == null || state == null) return;

            Clear();                        // the arrows leave the screen now...
            uidoc.RefreshActiveView();      // ...and the view is redrawn at once (the next Idling redraw comes too late for a pick that follows)

            try
            {
                new SprinklerCountWorkflowService().HandleArrowClick(uidoc, state.PipeId, arrow.End);
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                // Esc in the "Count another" pipe pick: the user is done
            }
            catch (UserFacingException ex)
            {
                SprinklerCountWindowService.ShowError(ex.Message);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[Dc3D] SprinklersCounter OnClick: " + ex);
                SprinklerCountWindowService.ShowError(ex.Message);
            }
        }
    }
}
