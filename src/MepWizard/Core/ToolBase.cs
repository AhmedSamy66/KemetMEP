using System;
using System.Collections.Generic;
using System.Diagnostics;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace MepWizard.Core
{
    /// <summary>
    /// Everything the Gizmo and Branch tools have in common: hover / click / typed-input state, the length session,
    /// render retry bookkeeping, and the hooks the <see cref="InteractionEngine"/> drives.
    /// A tool only supplies "what is under the mouse" and "how to create the element".
    /// </summary>
    internal abstract class ToolBase
    {
        private const int MaxRenderRetries = 5;

        public readonly object Sync = new object();

        private PickTarget _hover, _click;
        private readonly Queue<InputEvt> _input = new Queue<InputEvt>();

        public bool NeedsRefresh;
        public bool Busy;                       // true while an element is being created: hooks ignore input
        public bool CancelRequested;            // set from the hooks, executed in Idling
        public LengthSession Session;           // non-null while the length is being chosen
        public int HoverCursorX, HoverCursorY;  // screen position the hover was computed at
        public int RenderCount, RenderRetries;

        // ------------------------------------------------------------ what a tool must / may provide
        public abstract string Title { get; }

        /// <summary>Called once at startup, after the settings are loaded and before the ribbon is built.</summary>
        public virtual void Initialize() { }

        /// <summary>The document changed since the last idle (an element was modified, added, deleted, undo...). Runs in Idling.</summary>
        public virtual void OnDocumentChanged(UIDocument uidoc) { }

        /// <summary>The tool has something to show and interact with.</summary>
        public abstract bool Active { get; }

        /// <summary>Last word of the tooltip hint: "Esc / Right-click = {CancelHint}".</summary>
        public abstract string CancelHint { get; }

        /// <summary>Branch: a click away from the spokes ends the tool.</summary>
        public virtual bool CancelOnMiss { get { return false; } }

        /// <summary>Branch: Esc (outside a length session) ends the tool.</summary>
        public virtual bool CancelOnEscape { get { return false; } }

        /// <summary>Returns what is under the mouse (pixel coordinates inside the view), or null.</summary>
        public abstract PickTarget FindHover(CameraSnapshot cam, double mx, double my, double w, double h);

        /// <summary>Creates the new element. message = null means everything went fine.</summary>
        public abstract ElementId CreateElement(Document doc, PickTarget target, double lengthFt, out string message);

        /// <summary>Runs after <see cref="CreateElement"/> (select the new element, rebuild or end the tool).</summary>
        public virtual void AfterCreate(UIDocument uidoc, ElementId newId) { }

        /// <summary>This tool becomes the current one again after another tool (Branch) finished.</summary>
        public virtual void OnResumed(UIDocument uidoc) { }

        /// <summary>The tool shows a size picker and wants the + / - keys (they are then swallowed so Revit never sees them).</summary>
        public virtual bool WantsSizeKeys { get { return false; } }

        /// <summary>Net number of + (positive) and - (negative) key presses collected by the hook since the last idle.</summary>
        public int PendingSizeDelta;

        /// <summary>Applies <see cref="PendingSizeDelta"/> (runs in Idling).</summary>
        public virtual void ApplySizeKeys() { PendingSizeDelta = 0; }

        /// <summary>Shows / moves / hides the tool's own overlay window (runs in Idling while this tool is current).</summary>
        public virtual void UpdateOverlay(UIDocument uidoc) { }

        /// <summary>Hides the overlay (the tool is not current, or has ended).</summary>
        public virtual void HideOverlay() { }

        /// <summary>Executes a cancel request from the hooks (runs in Idling).</summary>
        protected virtual void OnCancel() { }

        public void ProcessPendingCancel()
        {
            if (!CancelRequested) return;
            CancelRequested = false;
            OnCancel();
        }

        // ------------------------------------------------------------ hover / click
        public PickTarget Hover { get { lock (Sync) { return _hover; } } }

        /// <summary>Returns true when the hover changed (the view then needs a redraw).</summary>
        public bool SetHover(PickTarget t)
        {
            lock (Sync)
            {
                PickTarget old = _hover;
                bool same = (old == null && t == null) || (old != null && t != null && old.IsSameAs(t));
                if (same) return false;
                _hover = t;
                return true;
            }
        }

        public void ClearHover() { lock (Sync) { _hover = null; } }

        public void QueueClick(PickTarget t) { lock (Sync) { _click = t; } }

        public PickTarget TakeClick() { lock (Sync) { PickTarget c = _click; _click = null; return c; } }

        // ------------------------------------------------------------ typed input
        public void Enqueue(InputEvt e) { lock (Sync) { if (_input.Count < 64) _input.Enqueue(e); } }

        public bool TryDequeueInput(out InputEvt e)
        {
            lock (Sync)
            {
                if (_input.Count > 0) { e = _input.Dequeue(); return true; }
            }
            e = default(InputEvt);
            return false;
        }

        public void ClearInput() { lock (Sync) { _input.Clear(); } }

        // ------------------------------------------------------------ session / state helpers
        /// <summary>Back to the gizmo without ending the tool.</summary>
        public void EndSession()
        {
            Session = null;
            ClearInput();
            LengthTooltip.Instance.Hide();
            NeedsRefresh = true;
        }

        /// <summary>Clears hover, click, typed input, the session and the render counters (state of the tool changed).</summary>
        protected void ResetInteraction()
        {
            lock (Sync) { _hover = null; _click = null; _input.Clear(); }
            Session = null;
            RenderCount = 0;
            RenderRetries = 0;
            LengthTooltip.Instance.Hide();
            NeedsRefresh = true;
        }

        // ------------------------------------------------------------ rendering helpers (used by the servers)
        /// <summary>
        /// Captures the camera for this frame. Returns null when the frame is transitional and must be skipped
        /// (a redraw is requested automatically, at most <see cref="MaxRenderRetries"/> times in a row).
        /// </summary>
        public CameraSnapshot BeginRender(View view)
        {
            bool consistent;
            CameraSnapshot cam = ViewCameras.Capture(view, out consistent);
            RenderCount++;

            if (!consistent && RenderRetries < MaxRenderRetries)
            {
                RenderRetries++;
                NeedsRefresh = true;
                if (RenderCount <= 8)
                    Debug.WriteLine(string.Format(
                        "[MepWizard] {0} render #{1} view={2} SKIPPED (camera aspect {3:F3} != viewport aspect {4:F3})",
                        Title, RenderCount, view.Id, cam.HExtent / cam.VExtent, cam.ViewportW / cam.ViewportH));
                return null;
            }

            ViewCameras.Set(cam);   // hover and rays use it (one camera per view)
            return cam;
        }

        /// <summary>Something could not be drawn yet (camera not ready): draw again shortly.</summary>
        public void RequestRedrawRetry()
        {
            if (RenderRetries >= MaxRenderRetries) return;
            RenderRetries++;
            NeedsRefresh = true;
        }
    }
}
