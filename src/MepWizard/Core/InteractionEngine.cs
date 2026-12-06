using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using MepWizard.Config;

namespace MepWizard.Core
{
    /// <summary>
    /// The single place that talks to the mouse / keyboard hooks and the Idling event.
    /// Only one tool is "current" at a time (priority = registration order), so the Gizmo and Branch tools can never
    /// fight over a click. The current tool gets hover updates, the length session and element creation.
    /// </summary>
    internal static class InteractionEngine
    {
        private static readonly List<ToolBase> Tools = new List<ToolBase>();
        private static ToolBase _lastCurrent;

        private static IntPtr _mouseHook = IntPtr.Zero, _keyHook = IntPtr.Zero;
        private static Native.HookProcDelegate _mouseProc, _keyProc;   // kept alive so the GC does not collect them
        private static bool _swallowLeftUp, _swallowRightUp;

        /// <summary>While true (e.g. during PickObject) no tool is current and the hooks pass everything through.</summary>
        public static volatile bool Suspended;

        // ---- watchdog: the hooks only act while Revit is really idling. When Idling stops (a modal dialog, a long command or
        // regeneration) the hover and the tool state are stale, and swallowing a click or a key would lose it for good.
        private const long StaleIdleMs = 600;
        private static long _lastIdleStamp = Stopwatch.GetTimestamp();
        private static bool _staleLogged;

        private static bool IdleAlive()
        {
            long elapsedMs = (Stopwatch.GetTimestamp() - _lastIdleStamp) * 1000 / Stopwatch.Frequency;
            bool alive = elapsedMs < StaleIdleMs;
            if (alive) _staleLogged = false;
            else if (!_staleLogged)
            {
                _staleLogged = true;
                Debug.WriteLine("[MepWizard] input hooks pass everything through: Revit has not been idling for " + elapsedMs + " ms");
            }
            return alive;
        }

        // ---- document changes: the tools get a chance to refresh what they show (in Idling, never inside the event)
        private static volatile bool _documentChanged;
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

        // ================================================================ registration
        /// <summary>Registers the tools in priority order (first = wins when several are active).</summary>
        public static void Register(params ToolBase[] tools)
        {
            Tools.Clear();
            Tools.AddRange(tools);
            foreach (ToolBase tool in Tools) tool.Initialize();
        }

        /// <summary>The tool that currently owns the mouse and keyboard, or null.</summary>
        public static ToolBase Current
        {
            get
            {
                if (Suspended) return null;
                foreach (ToolBase t in Tools)
                    if (t.Active) return t;
                return null;
            }
        }

        public static bool IsCurrent(ToolBase tool) { return ReferenceEquals(Current, tool); }

        public static void RequestRefresh()
        {
            foreach (ToolBase t in Tools) t.NeedsRefresh = true;
        }

        public static void Shutdown()
        {
            UninstallHooks();
            if (_watchedApp != null)
            {
                try { _watchedApp.DocumentChanged -= OnDocumentChanged; } catch { }
                _watchedApp = null;
            }
            LengthTooltip.Instance.Close();
            SizeBar.Instance.Close();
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
                foreach (ToolBase t in Tools) t.OnDocumentChanged(uidoc);
            }

            foreach (ToolBase t in Tools) t.ProcessPendingCancel();

            ToolBase tool = Current;
            if (!ReferenceEquals(tool, _lastCurrent))
            {
                ToolBase previous = _lastCurrent;
                _lastCurrent = tool;
                // another tool (Branch) just finished: let this one refresh what it shows
                if (tool != null && previous != null) tool.OnResumed(uidoc);
            }

            if (tool != null)
            {
                bool dark = Theme.Resolve(uiapp);
                if (dark != Theme.IsDark)
                {
                    Theme.IsDark = dark;
                    Theme.Rebuild();
                    tool.NeedsRefresh = true;
                }
            }

            bool refresh = false;
            foreach (ToolBase t in Tools)
            {
                if (!t.NeedsRefresh) continue;
                t.NeedsRefresh = false;
                refresh = true;
            }
            if (refresh) uidoc.RefreshActiveView();

            foreach (ToolBase t in Tools)
                if (!ReferenceEquals(t, tool)) t.HideOverlay();

            if (tool == null) { LengthTooltip.Instance.Hide(); return; }
            if (tool.Busy) return;

            e.SetRaiseWithoutDelay();   // keep Idling firing (needed for smooth hover)
            Thread.Sleep(4);            // do not eat a whole CPU core

            tool.ApplySizeKeys();       // + / - pressed while choosing a direction
            tool.UpdateOverlay(uidoc);  // size wheel (hidden by the tool itself while a length session runs)

            if (tool.Session != null) { ProcessSession(uidoc, tool); return; }
            LengthTooltip.Instance.Hide();

            PickTarget click = tool.TakeClick();
            if (click != null) { BeginSession(uidoc, tool, click); return; }

            UpdateHover(uidoc, tool);
        }

        // ================================================================ view helpers
        /// <summary>Cursor position inside the active view (pixels). Also refreshes the cached view size.</summary>
        private static bool TryGetCursorInView(UIDocument uidoc, out Native.POINT pt,
                                               out double mx, out double my, out double w, out double h)
        {
            mx = my = w = h = 0;
            pt = default(Native.POINT);

            bool fg = Native.IsRevitForeground();
            RevitForeground = fg;
            if (!fg || !Native.GetCursorPos(out pt)) return false;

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

        // ================================================================ hover
        private static void UpdateHover(UIDocument uidoc, ToolBase tool)
        {
            View view = uidoc.ActiveGraphicalView;
            CameraSnapshot cam = view != null ? ViewCameras.Get(view.Id) : null;   // camera of the current view

            Native.POINT pt; double mx, my, w, h;
            bool inView = TryGetCursorInView(uidoc, out pt, out mx, out my, out w, out h);
            CursorInView = inView;

            // no hover while the mouse is over the size bar
            PickTarget best = (inView && cam != null && !SizeBar.Instance.Contains(pt.X, pt.Y))
                ? tool.FindHover(cam, mx, my, w, h) : null;

            if (best != null)
            {
                // keep the cursor position fresh on every idle (not only when the hover changes)
                tool.HoverCursorX = pt.X;
                tool.HoverCursorY = pt.Y;
            }
            if (tool.SetHover(best)) uidoc.RefreshActiveView();   // redraw with the highlight
        }

        // ================================================================ length session
        private static void BeginSession(UIDocument uidoc, ToolBase tool, PickTarget target)
        {
            tool.ClearHover();
            tool.ClearInput();
            tool.Session = LengthSession.Begin(uidoc, target);
            tool.NeedsRefresh = true;
        }

        private static void ProcessSession(UIDocument uidoc, ToolBase tool)
        {
            LengthSession s = tool.Session;
            bool confirm = false, cancel = false;

            // 1) keyboard and clicks collected by the hooks
            InputEvt ev;
            while (tool.TryDequeueInput(out ev))
            {
                switch (ev.Kind)
                {
                    case InputKind.Char:
                        if (ev.Ch == '.' && s.Typed.IndexOf('.') >= 0) break;
                        if (s.Typed.Length < 9) s.Typed += ev.Ch;
                        break;
                    case InputKind.Back:
                        if (s.Typed.Length > 0) s.Typed = s.Typed.Substring(0, s.Typed.Length - 1);
                        break;
                    case InputKind.Confirm: confirm = true; break;
                    case InputKind.Cancel: cancel = true; break;
                }
            }
            if (cancel) { tool.EndSession(); return; }

            // 2) length: typed number or mouse
            Native.POINT pt; double mx, my, w, h;
            bool inView = TryGetCursorInView(uidoc, out pt, out mx, out my, out w, out h);
            CursorInView = inView;

            bool changed = false;
            View view = uidoc.ActiveGraphicalView;
            CameraSnapshot cam = view != null ? ViewCameras.Get(view.Id) : null;
            if (s.Typed.Length > 0) changed = s.ApplyTyped();
            else if (inView && cam != null) changed = s.UpdateFromMouse(cam, mx, my, w, h);

            if (confirm) { Confirm(uidoc, tool, s); return; }

            // 3) tooltip + redraw
            if (RevitForeground)
            {
                string main = s.Typed.Length > 0
                    ? s.Typed + " _ mm"
                    : s.LengthMm.ToString("0.#", CultureInfo.InvariantCulture) + " mm";
                string note = s.Target.Note;
                string sub = (note != null ? note + "\n" : "") +
                             (s.SnapText != null ? s.SnapText + "\n" : "") +
                             "Click / Enter = OK   Esc / Right-click = " + tool.CancelHint +
                             "\nType a number for exact length";
                LengthTooltip.Instance.Show(main, sub, pt.X + 18, pt.Y + 22);
            }
            else LengthTooltip.Instance.Hide();

            if (changed) uidoc.RefreshActiveView();
        }

        private static void Confirm(UIDocument uidoc, ToolBase tool, LengthSession s)
        {
            tool.Busy = true;   // hooks ignore input until we are done
            try
            {
                PickTarget target = s.Target;
                double length = s.LengthFt;

                tool.Session = null;
                tool.ClearInput();
                LengthTooltip.Instance.Hide();

                string message;
                ElementId newId = tool.CreateElement(uidoc.Document, target, length, out message);
                tool.AfterCreate(uidoc, newId);
                if (message != null) TaskDialog.Show(tool.Title, message);

                tool.NeedsRefresh = true;
            }
            finally { tool.Busy = false; }
        }

        // ================================================================ hooks
        /// <summary>Installs the hooks while any tool is active and removes them otherwise.</summary>
        public static void UpdateHooks()
        {
            bool any = false;
            foreach (ToolBase t in Tools)
                if (t.Active) { any = true; break; }

            if (any) InstallHooks();
            else UninstallHooks();
        }

        private static void InstallHooks()
        {
            IntPtr module = Native.GetModuleHandle(null);
            if (_mouseHook == IntPtr.Zero)
            {
                _mouseProc = MouseProc;
                _mouseHook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, _mouseProc, module, 0);
                if (_mouseHook == IntPtr.Zero)
                    Debug.WriteLine("[MepWizard] mouse hook failed: " + Marshal.GetLastWin32Error());
            }
            if (_keyHook == IntPtr.Zero)
            {
                _keyProc = KeyProc;
                _keyHook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, _keyProc, module, 0);
                if (_keyHook == IntPtr.Zero)
                    Debug.WriteLine("[MepWizard] keyboard hook failed: " + Marshal.GetLastWin32Error());
            }
        }

        private static void UninstallHooks()
        {
            if (_mouseHook != IntPtr.Zero) { Native.UnhookWindowsHookEx(_mouseHook); _mouseHook = IntPtr.Zero; }
            if (_keyHook != IntPtr.Zero) { Native.UnhookWindowsHookEx(_keyHook); _keyHook = IntPtr.Zero; }
            _swallowLeftUp = _swallowRightUp = false;
        }

        // Note: the hooks run on the UI thread and see all system input, so do not put a normal breakpoint in them
        // (use a tracepoint), keep them light and never call the Revit API from here.
        private static IntPtr MouseProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();

                // always finish a swallowed click, even if the tool changed or got busy in between
                if (msg == Native.WM_LBUTTONUP)
                {
                    if (_swallowLeftUp) { _swallowLeftUp = false; return (IntPtr)1; }
                }
                else if (msg == Native.WM_RBUTTONUP)
                {
                    if (_swallowRightUp) { _swallowRightUp = false; return (IntPtr)1; }
                }
                else if (msg == Native.WM_MOUSEWHEEL)
                {
                    // the mouse wheel over the size drop-down changes the size (and must not zoom the view)
                    ToolBase tool = Current;
                    if (tool != null && !tool.Busy && tool.WantsSizeKeys && IdleAlive() && OnWheel(tool, lParam)) return (IntPtr)1;
                }
                else if (msg == Native.WM_LBUTTONDOWN || msg == Native.WM_RBUTTONDOWN)
                {
                    ToolBase tool = Current;
                    if (tool != null && !tool.Busy)
                    {
                        if (!IdleAlive()) tool.ClearHover();   // do not trust the old hover: let the click through
                        else if (OnButtonDown(tool, msg)) return (IntPtr)1;
                    }
                }
            }
            return Native.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private static int _wheelAccum;

        /// <summary>Returns true when the mouse is over the size drop-down: the scroll is ours and must not reach Revit.</summary>
        private static bool OnWheel(ToolBase tool, IntPtr lParam)
        {
            Native.POINT p;
            int field = -1;
            if (Native.GetCursorPos(out p)) field = SizeBar.Instance.DropdownUnder(p.X, p.Y);
            if (field < 0)
            {
                _wheelAccum = 0;
                return false;
            }

            SizeBar.Instance.SetActive(field);   // the wheel changes the drop-down it is over

            // MSLLHOOKSTRUCT: POINT pt (8 bytes), then mouseData whose high word is the signed wheel delta
            int mouseData = Marshal.ReadInt32(lParam, 8);
            _wheelAccum += (short)((mouseData >> 16) & 0xFFFF);

            int steps = _wheelAccum / 120;   // one notch = 120 (smooth-scroll devices send smaller values)
            if (steps != 0)
            {
                _wheelAccum -= steps * 120;
                tool.PendingSizeDelta += steps;   // scroll up = larger (same as +)
            }
            return true;
        }

        /// <summary>Returns true when the click is ours and must not reach Revit.</summary>
        private static bool OnButtonDown(ToolBase tool, int msg)
        {
            bool inSession = tool.Session != null;

            if (msg == Native.WM_LBUTTONDOWN)
            {
                if (inSession)
                {
                    // left click inside the view = confirm the length
                    if (CursorInView && RevitForeground)
                    {
                        tool.Enqueue(new InputEvt { Kind = InputKind.Confirm });
                        _swallowLeftUp = true;
                        return true;
                    }
                    return false;
                }

                // a click on the size bar belongs to the bar: it must neither pick anything nor end the tool
                Native.POINT bp;
                if (Native.GetCursorPos(out bp) && SizeBar.Instance.Contains(bp.X, bp.Y)) return false;

                // click on the item under the mouse (only if the mouse has not moved far since the last hover)
                PickTarget hit = tool.Hover;
                Native.POINT p;
                int tol = (int)WizardConfig.General.PickRadiusPx + 4;
                if (hit != null && Native.GetCursorPos(out p) &&
                    Math.Abs(p.X - tool.HoverCursorX) <= tol &&
                    Math.Abs(p.Y - tool.HoverCursorY) <= tol)
                {
                    tool.QueueClick(hit);
                    _swallowLeftUp = true;
                    return true;
                }

                if (tool.CancelOnMiss) tool.CancelRequested = true;   // click away from the gizmo ends the tool (click is not swallowed)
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
                ToolBase tool = Current;
                if (tool != null && !tool.Busy && RevitForeground && IdleAlive())
                {
                    int msg = wParam.ToInt32();
                    bool down = msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN;
                    bool up = msg == Native.WM_KEYUP || msg == Native.WM_SYSKEYUP;
                    if (down || up)
                    {
                        int vk = Marshal.ReadInt32(lParam);   // KBDLLHOOKSTRUCT.vkCode
                        if (tool.Session != null)
                        {
                            bool modifier = (Native.GetAsyncKeyState(Native.VK_CONTROL) & 0x8000) != 0 ||
                                            (Native.GetAsyncKeyState(Native.VK_MENU) & 0x8000) != 0;
                            InputEvt ev;
                            if (!modifier && MapKey(vk, out ev))
                            {
                                if (down) tool.Enqueue(ev);
                                return (IntPtr)1;   // swallow, so Revit does not react to the key
                            }
                        }
                        else if (tool.WantsSizeKeys && SizeBar.Instance.IsTyping)
                        {
                            // a size is being typed in the bar: digits, '.', Backspace, Enter and Esc go to the bar
                            // (Esc only stops typing, it does not end the tool)
                            bool modifier = (Native.GetAsyncKeyState(Native.VK_CONTROL) & 0x8000) != 0 ||
                                            (Native.GetAsyncKeyState(Native.VK_MENU) & 0x8000) != 0;
                            InputEvt ev;
                            if (!modifier && vk == Native.VK_TAB && SizeBar.Instance.FieldCount > 1)
                            {
                                // Tab: commit this value and continue with the next one
                                if (down) tool.Enqueue(new InputEvt { Kind = InputKind.Tab });
                                return (IntPtr)1;
                            }
                            if (!modifier && MapKey(vk, out ev))
                            {
                                if (down) tool.Enqueue(ev);
                                return (IntPtr)1;
                            }
                        }
                        else if (down && vk == Native.VK_ESCAPE && tool.CancelOnEscape)
                        {
                            tool.CancelRequested = true;   // Esc outside a session ends the tool
                        }
                        else if (tool.WantsSizeKeys)
                        {
                            // + / - change the size in the bar. Swallowed so Revit does not see them.
                            bool modifier = (Native.GetAsyncKeyState(Native.VK_CONTROL) & 0x8000) != 0 ||
                                            (Native.GetAsyncKeyState(Native.VK_MENU) & 0x8000) != 0;
                            if (!modifier && vk == Native.VK_TAB && SizeBar.Instance.FieldCount > 1)
                            {
                                // Tab: switch between Width and Height (the one + / - and the wheel change)
                                if (down) tool.Enqueue(new InputEvt { Kind = InputKind.Tab });
                                return (IntPtr)1;
                            }
                            int delta = modifier ? 0 : SizeKeyDelta(vk);
                            if (delta != 0)
                            {
                                if (down) tool.PendingSizeDelta += delta;
                                return (IntPtr)1;
                            }
                        }
                    }
                }
            }
            return Native.CallNextHookEx(_keyHook, nCode, wParam, lParam);
        }

        /// <summary>+1 for the plus keys (main row "=" / "+" and numpad +), -1 for the minus keys, otherwise 0.</summary>
        private static int SizeKeyDelta(int vk)
        {
            if (vk == Native.VK_OEM_PLUS || vk == Native.VK_ADD) return 1;
            if (vk == Native.VK_OEM_MINUS || vk == Native.VK_SUBTRACT) return -1;
            return 0;
        }

        /// <summary>Screen rectangle (pixels) of the active view. False when it is not available.</summary>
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

        /// <summary>Digits (main row and numpad), decimal point, Backspace, Enter and Esc.</summary>
        private static bool MapKey(int vk, out InputEvt ev)
        {
            ev = default(InputEvt);
            bool shift = (Native.GetAsyncKeyState(Native.VK_SHIFT) & 0x8000) != 0;

            if (vk >= 0x30 && vk <= 0x39 && !shift) { ev.Kind = InputKind.Char; ev.Ch = (char)('0' + (vk - 0x30)); return true; }
            if (vk >= 0x60 && vk <= 0x69) { ev.Kind = InputKind.Char; ev.Ch = (char)('0' + (vk - 0x60)); return true; }
            if (vk == 0xBE || vk == 0x6E || vk == 0xBC) { ev.Kind = InputKind.Char; ev.Ch = '.'; return true; }   // . , and numpad .
            if (vk == Native.VK_BACK) { ev.Kind = InputKind.Back; return true; }
            if (vk == Native.VK_RETURN) { ev.Kind = InputKind.Confirm; return true; }
            if (vk == Native.VK_ESCAPE) { ev.Kind = InputKind.Cancel; return true; }
            return false;
        }
    }
}
