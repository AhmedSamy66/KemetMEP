using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;

namespace Kemet.Dc3D
{
    /// <summary>
    /// The single place that talks to the mouse / keyboard hooks and the Idling event. Only one tool is "current" at a time
    /// (priority = registration order), so two tools can never fight over a click. The current tool gets hover updates,
    /// clicks and its modal session.
    ///
    /// Wiring (see assets/example): in OnStartup call <see cref="Register"/> and subscribe Idling to <see cref="OnIdling"/>; in
    /// OnShutdown unsubscribe and call <see cref="Shutdown"/>.
    ///
    /// Threading rules that hold everywhere in this file:
    ///   * Revit API calls happen only in Idling (OnIdling and what it calls). The hooks only set flags / queue events.
    ///   * State shared between the hooks, Idling and the render is read and written under <see cref="Dc3DTool.Sync"/>.
    /// </summary>
    internal static class Dc3DEngine
    {
        private static readonly List<Dc3DTool> Tools = new List<Dc3DTool>();
        private static Dc3DTool _lastCurrent;

        private static IntPtr _mouseHook = IntPtr.Zero, _keyHook = IntPtr.Zero;
        private static Dc3DNative.HookProcDelegate _mouseProc, _keyProc;   // kept alive so the GC does not collect them
        private static bool _swallowLeftUp, _swallowRightUp;

        /// <summary>While true (a Revit command such as PickObject runs) no tool is current and the hooks pass everything through.</summary>
        public static volatile bool Suspended;

        // ---- watchdog: the hooks only act while Revit is really idling. When Idling stops (a modal dialog, a long command or
        // regeneration) the hover and the tool state are stale, and swallowing a click or a key would lose it for good.
        private static long _lastIdleStamp = Stopwatch.GetTimestamp();
        private static bool _staleLogged;

        private static bool IdleAlive()
        {
            long elapsedMs = (Stopwatch.GetTimestamp() - _lastIdleStamp) * 1000 / Stopwatch.Frequency;
            bool alive = elapsedMs < Dc3DOptions.StaleIdleMs;
            if (alive) _staleLogged = false;
            else if (!_staleLogged)
            {
                _staleLogged = true;
                Debug.WriteLine("[Dc3D] input hooks pass everything through: Revit has not been idling for " + elapsedMs + " ms");
            }
            return alive;
        }

        // ---- document changes: tools get a chance to refresh what they show (in Idling, never inside the event)
        private static volatile bool _documentChanged;
        private static volatile bool _redrawRequested;
        private static Autodesk.Revit.ApplicationServices.Application _watchedApp;

        private static void WatchDocuments(UIApplication uiapp)
        {
            if (_watchedApp != null || uiapp == null) return;
            _watchedApp = uiapp.Application;
            _watchedApp.DocumentChanged += OnDocumentChanged;
        }

        private static void OnDocumentChanged(object sender, Autodesk.Revit.DB.Events.DocumentChangedEventArgs e)
        {
            _documentChanged = true;   // only a flag: the work happens in Idling
        }

        public static bool CursorInView;
        public static bool RevitForeground;

        /// <summary>View size measured in Idling; fallback when DrawContext does not report one.</summary>
        public static double ViewportW = 1000, ViewportH = 700;

        // ---- screen areas owned by overlay windows (a size bar, a palette): no hover and no click-pick under them
        private static readonly List<Func<int, int, bool>> MouseBlockers = new List<Func<int, int, bool>>();

        /// <summary>Register a test "is this SCREEN point on my overlay window?" (for example <c>SizeBar.Contains</c>).</summary>
        public static void AddMouseBlocker(Func<int, int, bool> contains) { MouseBlockers.Add(contains); }

        private static bool OverBlocker(int x, int y)
        {
            foreach (Func<int, int, bool> f in MouseBlockers)
                if (f(x, y)) return true;
            return false;
        }

        // ================================================================ registration
        /// <summary>Registers the tools in priority order (first = wins when several are active).</summary>
        public static void Register(params Dc3DTool[] tools)
        {
            Tools.Clear();
            Tools.AddRange(tools);
            foreach (Dc3DTool tool in Tools) tool.Initialize();
        }

        /// <summary>The tool that currently owns the mouse and keyboard, or null.</summary>
        public static Dc3DTool Current
        {
            get
            {
                if (Suspended) return null;
                foreach (Dc3DTool t in Tools)
                    if (t.Active) return t;
                return null;
            }
        }

        public static bool IsCurrent(Dc3DTool tool) { return ReferenceEquals(Current, tool); }

        /// <summary>Redraw the active view on the next idle (safe from any thread / from RenderScene).</summary>
        public static void RequestRedraw() { _redrawRequested = true; }

        /// <summary>Redraw on the next idle and let every tool know its picture is stale.</summary>
        public static void RequestRefresh()
        {
            _redrawRequested = true;
            foreach (Dc3DTool t in Tools) t.NeedsRefresh = true;
        }

        /// <summary>Call from OnShutdown after unsubscribing Idling.</summary>
        public static void Shutdown()
        {
            UninstallHooks();
            if (_watchedApp != null)
            {
                try { _watchedApp.DocumentChanged -= OnDocumentChanged; } catch { }
                _watchedApp = null;
            }
            CursorTooltip.Instance.Close();
            ViewCameras.Clear();
        }

        // ================================================================ Idling
        public static void OnIdling(UIApplication uiapp, IdlingEventArgs e)
        {
            _lastIdleStamp = Stopwatch.GetTimestamp();   // heartbeat for the hooks (see IdleAlive)

            WatchDocuments(uiapp);

            UIDocument uidoc = uiapp == null ? null : uiapp.ActiveUIDocument;
            if (uidoc == null) return;

            if (_documentChanged)
            {
                _documentChanged = false;
                foreach (Dc3DTool t in Tools) t.OnDocumentChanged(uidoc);
            }

            foreach (Dc3DTool t in Tools) t.ProcessPendingCancel();

            Dc3DTool tool = Current;
            if (!ReferenceEquals(tool, _lastCurrent))
            {
                Dc3DTool previous = _lastCurrent;
                _lastCurrent = tool;
                // another tool just finished: let this one refresh what it shows
                if (tool != null && previous != null) tool.OnResumed(uidoc);
            }

            if (tool != null && Dc3DTheme.Update(uiapp)) tool.NeedsRefresh = true;   // Light <-> Dark changed

            bool refresh = _redrawRequested;
            _redrawRequested = false;
            foreach (Dc3DTool t in Tools)
            {
                if (!t.NeedsRefresh) continue;
                t.NeedsRefresh = false;
                refresh = true;
            }
            if (refresh) uidoc.RefreshActiveView();

            foreach (Dc3DTool t in Tools)
                if (!ReferenceEquals(t, tool)) t.OnInactive();

            if (tool == null) { CursorTooltip.Instance.Hide(); return; }
            if (tool.Busy) return;

            e.SetRaiseWithoutDelay();   // keep Idling firing (needed for smooth hover)
            Thread.Sleep(4);            // do not eat a whole CPU core

            tool.OnIdle(uidoc);

            if (tool.Session != null) { ProcessSession(uidoc, tool); return; }
            CursorTooltip.Instance.Hide();

            Dc3DHit click = tool.TakeClick();
            if (click != null)
            {
                tool.Busy = true;
                try { tool.OnClick(uidoc, click); }
                finally { tool.Busy = false; }
                tool.NeedsRefresh = true;
                return;
            }

            UpdateHover(uidoc, tool);
        }

        // ================================================================ view helpers
        /// <summary>Cursor position inside the active view (pixels). Also refreshes the cached view size and the foreground flag.</summary>
        public static bool TryGetCursorInView(UIDocument uidoc, out Dc3DNative.POINT pt,
                                              out double mx, out double my, out double w, out double h)
        {
            mx = my = w = h = 0;
            pt = default(Dc3DNative.POINT);

            bool fg = Dc3DNative.IsRevitForeground();
            RevitForeground = fg;
            if (!fg || !Dc3DNative.GetCursorPos(out pt)) return false;

            View view = uidoc.ActiveGraphicalView;
            if (view == null) return false;

            UIView uiv = null;
            foreach (UIView v in uidoc.GetOpenUIViews())
                if (v.ViewId == view.Id) { uiv = v; break; }
            if (uiv == null) return false;

            var rect = uiv.GetWindowRectangle();
            w = rect.Right - rect.Left;
            h = rect.Bottom - rect.Top;
            if (w > 0 && h > 0) { ViewportW = w; ViewportH = h; }

            mx = pt.X - rect.Left;
            my = pt.Y - rect.Top;
            return w > 0 && h > 0 && mx >= 0 && my >= 0 && mx <= w && my <= h;
        }

        /// <summary>Screen rectangle (pixels) of the active view (to place an overlay window). False when not available.</summary>
        public static bool TryGetViewRect(UIDocument uidoc, out int left, out int top, out int right, out int bottom)
        {
            left = top = right = bottom = 0;

            View view = uidoc.ActiveGraphicalView;
            if (view == null) return false;

            UIView uiv = null;
            foreach (UIView v in uidoc.GetOpenUIViews())
                if (v.ViewId == view.Id) { uiv = v; break; }
            if (uiv == null) return false;

            var rect = uiv.GetWindowRectangle();
            if (rect.Right <= rect.Left || rect.Bottom <= rect.Top) return false;

            left = rect.Left; top = rect.Top; right = rect.Right; bottom = rect.Bottom;
            return true;
        }

        // ================================================================ hover
        private static void UpdateHover(UIDocument uidoc, Dc3DTool tool)
        {
            View view = uidoc.ActiveGraphicalView;
            CameraSnapshot cam = view != null ? ViewCameras.Get(view.Id) : null;   // camera of the current view

            Dc3DNative.POINT pt; double mx, my, w, h;
            bool inView = TryGetCursorInView(uidoc, out pt, out mx, out my, out w, out h);
            CursorInView = inView;

            Dc3DHit best = (inView && cam != null && !OverBlocker(pt.X, pt.Y))
                ? tool.FindHover(cam, mx, my, w, h) : null;

            if (best != null)
            {
                // keep the cursor position fresh on every idle (not only when the hover changes)
                tool.HoverCursorX = pt.X;
                tool.HoverCursorY = pt.Y;
            }
            if (tool.SetHover(best)) uidoc.RefreshActiveView();   // redraw with the highlight
        }

        // ================================================================ modal session
        private static void ProcessSession(UIDocument uidoc, Dc3DTool tool)
        {
            IDc3DSession s = tool.Session;
            bool confirm = false, cancel = false;

            // 1) keyboard and clicks collected by the hooks
            InputEvt ev;
            while (tool.TryDequeueInput(out ev))
            {
                switch (ev.Kind)
                {
                    case InputKind.Confirm: confirm = true; break;
                    case InputKind.Cancel: cancel = true; break;
                    default: s.OnInput(ev); break;
                }
            }
            if (cancel) { tool.EndSession(); return; }

            // 2) the preview follows the mouse
            Dc3DNative.POINT pt; double mx, my, w, h;
            bool inView = TryGetCursorInView(uidoc, out pt, out mx, out my, out w, out h);
            CursorInView = inView;

            View view = uidoc.ActiveGraphicalView;
            CameraSnapshot cam = view != null ? ViewCameras.Get(view.Id) : null;
            bool changed = cam != null && s.Update(uidoc, cam, mx, my, w, h, inView);

            if (confirm)
            {
                tool.Busy = true;   // hooks ignore input until we are done
                try
                {
                    tool.Session = null;
                    tool.ClearInput();
                    CursorTooltip.Instance.Hide();
                    tool.OnSessionConfirmed(uidoc, s);
                    tool.NeedsRefresh = true;
                }
                finally { tool.Busy = false; }
                return;
            }

            // 3) tooltip + redraw
            if (RevitForeground && s.TooltipMain != null)
                CursorTooltip.Instance.Show(s.TooltipMain, s.TooltipSub, pt.X + 18, pt.Y + 22);
            else CursorTooltip.Instance.Hide();

            if (changed) uidoc.RefreshActiveView();
        }

        // ================================================================ hooks
        /// <summary>
        /// Installs the hooks while any tool is active and removes them otherwise. Call it whenever a tool's
        /// <see cref="Dc3DTool.Active"/> may have changed (after setting its shapes, in SelectionChanged...).
        /// </summary>
        public static void UpdateHooks()
        {
            bool any = false;
            foreach (Dc3DTool t in Tools)
                if (t.Active) { any = true; break; }

            if (any) InstallHooks();
            else UninstallHooks();
        }

        private static void InstallHooks()
        {
            IntPtr module = Dc3DNative.GetModuleHandle(null);
            if (_mouseHook == IntPtr.Zero)
            {
                _mouseProc = MouseProc;
                _mouseHook = Dc3DNative.SetWindowsHookEx(Dc3DNative.WH_MOUSE_LL, _mouseProc, module, 0);
                if (_mouseHook == IntPtr.Zero)
                    Debug.WriteLine("[Dc3D] mouse hook failed: " + Marshal.GetLastWin32Error());
            }
            if (_keyHook == IntPtr.Zero)
            {
                _keyProc = KeyProc;
                _keyHook = Dc3DNative.SetWindowsHookEx(Dc3DNative.WH_KEYBOARD_LL, _keyProc, module, 0);
                if (_keyHook == IntPtr.Zero)
                    Debug.WriteLine("[Dc3D] keyboard hook failed: " + Marshal.GetLastWin32Error());
            }
        }

        private static void UninstallHooks()
        {
            if (_mouseHook != IntPtr.Zero) { Dc3DNative.UnhookWindowsHookEx(_mouseHook); _mouseHook = IntPtr.Zero; }
            if (_keyHook != IntPtr.Zero) { Dc3DNative.UnhookWindowsHookEx(_keyHook); _keyHook = IntPtr.Zero; }
            _swallowLeftUp = _swallowRightUp = false;
        }

        // Note: the hooks run on the UI thread and see ALL system input, so do not put a normal breakpoint in them (use a
        // tracepoint), keep them light and never call the Revit API from here.
        private static IntPtr MouseProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();

                // always finish a swallowed click, even if the tool changed or got busy in between
                if (msg == Dc3DNative.WM_LBUTTONUP)
                {
                    if (_swallowLeftUp) { _swallowLeftUp = false; return (IntPtr)1; }
                }
                else if (msg == Dc3DNative.WM_RBUTTONUP)
                {
                    if (_swallowRightUp) { _swallowRightUp = false; return (IntPtr)1; }
                }
                else if (msg == Dc3DNative.WM_MOUSEWHEEL)
                {
                    Dc3DTool tool = Current;
                    if (tool != null && !tool.Busy && IdleAlive())
                    {
                        // MSLLHOOKSTRUCT: POINT pt (8 bytes), then mouseData whose high word is the signed wheel delta
                        int mouseData = Marshal.ReadInt32(lParam, 8);
                        int delta = (short)((mouseData >> 16) & 0xFFFF);
                        Dc3DNative.POINT p;
                        if (Dc3DNative.GetCursorPos(out p) && tool.FilterWheel(delta, p.X, p.Y)) return (IntPtr)1;
                    }
                }
                else if (msg == Dc3DNative.WM_LBUTTONDOWN || msg == Dc3DNative.WM_RBUTTONDOWN)
                {
                    Dc3DTool tool = Current;
                    if (tool != null && !tool.Busy)
                    {
                        if (!IdleAlive()) tool.ClearHover();   // do not trust the old hover: let the click through
                        else if (OnButtonDown(tool, msg)) return (IntPtr)1;
                    }
                }
            }
            return Dc3DNative.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        /// <summary>Returns true when the click is ours and must not reach Revit.</summary>
        private static bool OnButtonDown(Dc3DTool tool, int msg)
        {
            bool inSession = tool.Session != null;

            if (msg == Dc3DNative.WM_LBUTTONDOWN)
            {
                if (inSession)
                {
                    // left click inside the view = confirm
                    if (CursorInView && RevitForeground)
                    {
                        tool.Enqueue(new InputEvt { Kind = InputKind.Confirm });
                        _swallowLeftUp = true;
                        return true;
                    }
                    return false;
                }

                // a click on an overlay window belongs to it: it must neither pick anything nor end the tool
                Dc3DNative.POINT bp;
                if (Dc3DNative.GetCursorPos(out bp) && OverBlocker(bp.X, bp.Y)) return false;

                // click on the shape under the mouse (only if the mouse has not moved far since the last hover)
                Dc3DHit hit = tool.Hover;
                Dc3DNative.POINT p;
                int tol = (int)Dc3DOptions.PickRadiusPx + Dc3DOptions.ClickTolerancePx;
                if (hit != null && Dc3DNative.GetCursorPos(out p) &&
                    Math.Abs(p.X - tool.HoverCursorX) <= tol &&
                    Math.Abs(p.Y - tool.HoverCursorY) <= tol)
                {
                    tool.QueueClick(hit);
                    _swallowLeftUp = true;
                    return true;
                }

                if (tool.CancelOnMiss) tool.CancelRequested = true;   // click away from the shapes ends the tool (not swallowed)
                return false;
            }

            // right button
            if (inSession && CursorInView && RevitForeground)
            {
                tool.Enqueue(new InputEvt { Kind = InputKind.Cancel });
                _swallowRightUp = true;
                return true;
            }
            return false;
        }

        private static IntPtr KeyProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                Dc3DTool tool = Current;
                if (tool != null && !tool.Busy && RevitForeground && IdleAlive())
                {
                    int msg = wParam.ToInt32();
                    bool down = msg == Dc3DNative.WM_KEYDOWN || msg == Dc3DNative.WM_SYSKEYDOWN;
                    bool up = msg == Dc3DNative.WM_KEYUP || msg == Dc3DNative.WM_SYSKEYUP;
                    if (down || up)
                    {
                        int vk = Marshal.ReadInt32(lParam);   // KBDLLHOOKSTRUCT.vkCode
                        bool modifier = Dc3DNative.ModifierHeld();

                        if (tool.Session != null)
                        {
                            InputEvt ev;
                            if (!modifier && MapKey(vk, out ev))
                            {
                                if (down) tool.Enqueue(ev);
                                return (IntPtr)1;   // swallow, so Revit does not react to the key
                            }
                        }
                        else if (tool.FilterKey(vk, down, modifier))
                        {
                            return (IntPtr)1;
                        }
                        else if (down && vk == Dc3DNative.VK_ESCAPE && tool.CancelOnEscape)
                        {
                            tool.CancelRequested = true;   // Esc outside a session ends the tool
                        }
                    }
                }
            }
            return Dc3DNative.CallNextHookEx(_keyHook, nCode, wParam, lParam);
        }

        /// <summary>Digits (main row and numpad), decimal point, Backspace, Enter and Esc. Shared with tools that type numbers.</summary>
        public static bool MapKey(int vk, out InputEvt ev)
        {
            ev = default(InputEvt);
            bool shift = (Dc3DNative.GetAsyncKeyState(Dc3DNative.VK_SHIFT) & 0x8000) != 0;

            if (vk >= 0x30 && vk <= 0x39 && !shift) { ev.Kind = InputKind.Char; ev.Ch = (char)('0' + (vk - 0x30)); return true; }
            if (vk >= 0x60 && vk <= 0x69) { ev.Kind = InputKind.Char; ev.Ch = (char)('0' + (vk - 0x60)); return true; }
            if (vk == 0xBE || vk == 0x6E || vk == 0xBC) { ev.Kind = InputKind.Char; ev.Ch = '.'; return true; }   // . , and numpad .
            if (vk == Dc3DNative.VK_BACK) { ev.Kind = InputKind.Back; return true; }
            if (vk == Dc3DNative.VK_RETURN) { ev.Kind = InputKind.Confirm; return true; }
            if (vk == Dc3DNative.VK_ESCAPE) { ev.Kind = InputKind.Cancel; return true; }
            return false;
        }
    }
}
