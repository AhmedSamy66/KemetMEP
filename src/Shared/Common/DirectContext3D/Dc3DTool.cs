using System;
using System.Collections.Generic;
using System.Diagnostics;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace Kemet.Dc3D
{
    internal enum InputKind { Char, Back, Confirm, Cancel, Tab }

    internal struct InputEvt
    {
        public InputKind Kind;
        public char Ch;
    }

    /// <summary>
    /// What the mouse is over / what was clicked. The base wraps a <see cref="ScreenShape"/>; a tool that needs more
    /// (a handle, a direction, a slope...) derives its own hit type and overrides <see cref="IsSameAs"/>.
    /// </summary>
    internal class Dc3DHit
    {
        public readonly ScreenShape Shape;
        public Dc3DHit(ScreenShape shape) { Shape = shape; }

        /// <summary>True when both hits are the same shape (hover change detection: a redraw is requested only when it changes).</summary>
        public virtual bool IsSameAs(Dc3DHit other) { return other != null && other.Shape == Shape; }

        /// <summary>Optional first line of the cursor tooltip while a session runs, or null.</summary>
        public virtual string Note { get { return null; } }
    }

    /// <summary>
    /// A modal "preview while the mouse moves" interaction that starts after a click (choose a length, drag a handle, place
    /// a point...). While a session runs the engine routes keys and clicks to it: left click / Enter = confirm,
    /// right click / Esc = cancel, digits / Backspace = <see cref="OnInput"/>.
    /// </summary>
    internal interface IDc3DSession
    {
        /// <summary>Runs every idle. Returns true when the preview changed (the engine then redraws the view).</summary>
        bool Update(UIDocument uidoc, CameraSnapshot cam, double mx, double my, double w, double h, bool cursorInView);

        /// <summary>A typed character or Backspace (Confirm / Cancel are handled by the engine).</summary>
        void OnInput(InputEvt e);

        /// <summary>Big line of the cursor tooltip (for example "850 mm"), or null for no tooltip.</summary>
        string TooltipMain { get; }

        /// <summary>Small lines under it (hints, snap description), or null.</summary>
        string TooltipSub { get; }
    }

    /// <summary>Counts skipped frames so a camera that never becomes consistent is accepted after a few retries.</summary>
    internal sealed class RenderGuard
    {
        public int RenderCount, RetryCount;
        public void Reset() { RenderCount = 0; RetryCount = 0; }
    }

    /// <summary>
    /// Everything an interactive DirectContext3D tool needs besides drawing: hover / click / typed-input state, an optional
    /// modal session, document-change and Idling hooks. A concrete tool supplies "is there anything to show", "what is under
    /// the mouse" and "what a click does"; <see cref="Dc3DEngine"/> drives it. The matching server (<see cref="Dc3DServerBase"/>)
    /// reads the tool's state to draw.
    /// </summary>
    internal abstract class Dc3DTool
    {
        /// <summary>Lock for state shared with the render: the render and Idling can overlap, so lock while reading or writing.</summary>
        public readonly object Sync = new object();

        public readonly RenderGuard Guard = new RenderGuard();

        private Dc3DHit _hover, _click;
        private readonly Queue<InputEvt> _input = new Queue<InputEvt>();

        /// <summary>Ask the engine to redraw the active view on the next idle.</summary>
        public bool NeedsRefresh;

        /// <summary>True while something is being processed (an element is being created...): the hooks ignore all input.</summary>
        public bool Busy;

        /// <summary>Set from the hooks, executed in Idling (the hooks never touch the Revit API).</summary>
        public bool CancelRequested;

        /// <summary>Non-null while a modal session runs.</summary>
        public IDc3DSession Session;

        /// <summary>Screen position the current hover was computed at (clicks are matched to it).</summary>
        public int HoverCursorX, HoverCursorY;

        // ------------------------------------------------------------ what a tool provides
        public abstract string Title { get; }

        /// <summary>The tool has something to show and interact with. The engine installs the hooks only while this is true.</summary>
        public abstract bool Active { get; }

        /// <summary>The shape under the mouse (pixel coordinates inside the view), or null. Called from Idling.</summary>
        public abstract Dc3DHit FindHover(CameraSnapshot cam, double mx, double my, double w, double h);

        /// <summary>The user clicked the hovered shape. Runs in Idling, so the Revit API is available. Typically starts a session.</summary>
        public abstract void OnClick(UIDocument uidoc, Dc3DHit hit);

        /// <summary>A session was confirmed (click / Enter). Runs in Idling; <see cref="Session"/> is already cleared.</summary>
        public virtual void OnSessionConfirmed(UIDocument uidoc, IDc3DSession session) { }

        /// <summary>Called once at startup (from <see cref="Dc3DEngine.Register"/>).</summary>
        public virtual void Initialize() { }

        /// <summary>Runs every idle while this tool is current (animation, overlays, polling). Keep it cheap.</summary>
        public virtual void OnIdle(UIDocument uidoc) { }

        /// <summary>The document changed since the last idle (modify, add, delete, undo...). Runs in Idling, never inside the event.</summary>
        public virtual void OnDocumentChanged(UIDocument uidoc) { }

        /// <summary>Another tool finished and this one became current again: rebuild what it shows.</summary>
        public virtual void OnResumed(UIDocument uidoc) { }

        /// <summary>The tool is not current any more: hide its overlay windows.</summary>
        public virtual void OnInactive() { }

        /// <summary>Executes a cancel request raised by the hooks (Esc / click away). Typically clears the tool's shapes.</summary>
        protected virtual void OnCancel() { }

        /// <summary>A click on empty space ends the tool (it is not swallowed, Revit still gets it).</summary>
        public virtual bool CancelOnMiss { get { return false; } }

        /// <summary>Esc outside a session ends the tool.</summary>
        public virtual bool CancelOnEscape { get { return false; } }

        /// <summary>
        /// Keyboard filter for the keys the engine does not handle itself (outside a session). Return true to swallow the key so
        /// Revit never sees it. Runs inside the hook: no Revit API, no heavy work, only queue / flag changes.
        /// </summary>
        public virtual bool FilterKey(int vk, bool down, bool modifierHeld) { return false; }

        /// <summary>Mouse wheel filter (delta in multiples of 120). Return true to swallow it so the view does not zoom.</summary>
        public virtual bool FilterWheel(int delta, int screenX, int screenY) { return false; }

        // ------------------------------------------------------------ cancel
        public void ProcessPendingCancel()
        {
            if (!CancelRequested) return;
            CancelRequested = false;
            OnCancel();
        }

        // ------------------------------------------------------------ hover / click
        public Dc3DHit Hover { get { lock (Sync) { return _hover; } } }

        /// <summary>Returns true when the hover changed (the view then needs a redraw).</summary>
        public bool SetHover(Dc3DHit t)
        {
            lock (Sync)
            {
                Dc3DHit old = _hover;
                bool same = (old == null && t == null) || (old != null && t != null && old.IsSameAs(t));
                if (same) return false;
                _hover = t;
                return true;
            }
        }

        public void ClearHover() { lock (Sync) { _hover = null; } }

        public void QueueClick(Dc3DHit t) { lock (Sync) { _click = t; } }

        public Dc3DHit TakeClick() { lock (Sync) { Dc3DHit c = _click; _click = null; return c; } }

        // ------------------------------------------------------------ typed input (filled by the hook, drained in Idling)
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

        // ------------------------------------------------------------ session helpers
        /// <summary>Starts a modal session (call it from <see cref="OnClick"/>).</summary>
        public void StartSession(IDc3DSession session)
        {
            ClearHover();
            ClearInput();
            Session = session;
            NeedsRefresh = true;
        }

        /// <summary>Back to the plain hover state without ending the tool.</summary>
        public void EndSession()
        {
            Session = null;
            ClearInput();
            CursorTooltip.Instance.Hide();
            NeedsRefresh = true;
        }

        /// <summary>Clears hover, click, typed input, the session and the render counters (the state of the tool changed).</summary>
        protected void ResetInteraction()
        {
            lock (Sync) { _hover = null; _click = null; _input.Clear(); }
            Session = null;
            Guard.Reset();
            CursorTooltip.Instance.Hide();
            NeedsRefresh = true;
        }

        // ------------------------------------------------------------ rendering helpers (used by the servers)
        /// <summary>
        /// Captures the camera for this frame. Returns null when the frame is transitional and must be skipped
        /// (a redraw is requested automatically, at most <see cref="Dc3DOptions.MaxRenderRetries"/> times in a row).
        /// Also stores the camera so hover and picking rays use the same one.
        /// </summary>
        public CameraSnapshot BeginRender(View view)
        {
            return Dc3DRender.Begin(view, Guard, () => NeedsRefresh = true);
        }

        /// <summary>Something could not be drawn yet (camera not ready): draw again shortly.</summary>
        public void RequestRedrawRetry()
        {
            if (Guard.RetryCount >= Dc3DOptions.MaxRenderRetries) return;
            Guard.RetryCount++;
            NeedsRefresh = true;
        }
    }

    /// <summary>The camera / consistency part of a render, shared by tools and tool-less servers.</summary>
    internal static class Dc3DRender
    {
        public static CameraSnapshot Begin(View view, RenderGuard guard, Action requestRefresh)
        {
            bool consistent;
            CameraSnapshot cam = ViewCameras.Capture(view, out consistent);
            guard.RenderCount++;

            if (!consistent && guard.RetryCount < Dc3DOptions.MaxRenderRetries)
            {
                guard.RetryCount++;
                requestRefresh();
                if (guard.RenderCount <= 8)
                    Debug.WriteLine(string.Format(
                        "[Dc3D] render #{0} view={1} SKIPPED (camera aspect {2:F3} != viewport aspect {3:F3})",
                        guard.RenderCount, view.Id, cam.HExtent / cam.VExtent, cam.ViewportW / cam.ViewportH));
                return null;
            }

            ViewCameras.Set(cam);
            return cam;
        }
    }
}
