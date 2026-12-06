using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace MepWizard.Core
{
    /// <summary>One value shown in the size bar (Diameter, or Width and Height).</summary>
    internal class SizeBarField
    {
        public string Label;     // "Diameter", "Width", "Height"
        public string[] Texts;   // the sizes as shown, largest first
        public int Selected;     // index in Texts: the size that is selected now
    }

    /// <summary>
    /// The size bar: a slim floating bar at the top-centre of the view with an icon and one or two values (Diameter, or
    /// Width and Height). Each value is an editable drop-down: pick a size in the list, or click the value, type a number
    /// and press Enter (the nearest size is selected). The bar never takes the focus from Revit (non-activating window):
    /// typing is collected by the keyboard hook (<see cref="Feed"/>), and + / -, Tab (next value) and the mouse wheel over a
    /// drop-down work too. The colours come from Settings (Theme.Bar*).
    /// </summary>
    internal sealed class SizeBar
    {
        public static readonly SizeBar Instance = new SizeBar();

        /// <summary>A size was picked in a drop-down: (value index, size index in that value's list).</summary>
        public event Action<int, int> Chosen;

        /// <summary>A number was typed and confirmed with Enter: (value index, number in the project's size unit).</summary>
        public event Action<int, double> Typed;

        // sizes are in device independent pixels
        private const double MinBarWidth = 290, BarHeight = 44, Shadow = 12, TopOffset = 20;
        private const double FieldGap = 16, ItemHeight = 28;
        private const int MaxVisibleItems = 7;

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x80;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const uint SWP_NOSIZE = 0x1, SWP_NOACTIVATE = 0x10;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        /// <summary>Everything that belongs to one value: label, editable drop-down, its list and its state.</summary>
        private sealed class FieldView
        {
            public int Index;
            public TextBlock Label, Value;
            public Border Field, Sep, ArrowZone, CaretLeft, CaretRight, Button, ListBorder;
            public Path Chevron;
            public ScrollViewer Scroll;
            public StackPanel ItemsPanel;
            public Border[] ItemBorders;
            public TextBlock[] ItemTexts;
            public string[] Texts;
            public int Selected = -1, Hover = -1;
            public bool Open, Typing, ButtonHover;
            public string Buffer = "";
        }

        private Window _w;
        private IntPtr _hwnd;
        private StackPanel _root;
        private Border _frame, _icon;
        private TextBlock _iconText;
        private Grid _fieldsHost, _listHost;
        private FieldView[] _views;
        private SizeBarField[] _lastFields;
        private int _active;

        private Brush _fg, _accent, _accentSoft, _accentEdge, _hoverBg, _buttonBg, _line, _surface;
        private string _themeKey;

        private bool _visible;
        private int _lastX = int.MinValue, _lastY = int.MinValue;

        // ------------------------------------------------------------ queries used by the hooks
        /// <summary>True while one of the values is being typed into (the keyboard hook then sends the keys to <see cref="Feed"/>).</summary>
        public bool IsTyping
        {
            get
            {
                if (_views == null) return false;
                foreach (FieldView v in _views) if (v.Typing) return true;
                return false;
            }
        }

        /// <summary>How many values the bar shows (1 or 2).</summary>
        public int FieldCount { get { return _views == null ? 0 : _views.Length; } }

        /// <summary>The value that + / - change (the one last used).</summary>
        public int ActiveIndex { get { return _active; } }

        public void SetActive(int index)
        {
            if (_views == null || index < 0 || index >= _views.Length || index == _active) return;
            _active = index;
            StyleAll();
        }

        /// <summary>True when the screen point is over the visible bar or an open list (not over the shadow around it).</summary>
        public bool Contains(int x, int y)
        {
            if (!_visible || _views == null) return false;
            if (Over(_frame, x, y)) return true;
            foreach (FieldView v in _views) if (v.Open && Over(v.ListBorder, x, y)) return true;
            return false;
        }

        /// <summary>Index of the value whose drop-down (field, arrow or open list) is under the point, or -1. The mouse wheel works there.</summary>
        public int DropdownUnder(int x, int y)
        {
            if (!_visible || _views == null) return -1;
            foreach (FieldView v in _views)
                if (Over(v.Button, x, y) || (v.Open && Over(v.ListBorder, x, y))) return v.Index;
            return -1;
        }

        private bool Over(FrameworkElement e, int x, int y)
        {
            try
            {
                if (e == null || !e.IsVisible) return false;
                double s = Scale();
                System.Windows.Point p = e.PointToScreen(new System.Windows.Point(0, 0));   // device pixels
                return x >= p.X && x < p.X + e.ActualWidth * s && y >= p.Y && y < p.Y + e.ActualHeight * s;
            }
            catch { return false; }
        }

        // ------------------------------------------------------------ keys collected by the hook
        /// <summary>
        /// Tab = next value (it keeps typing if a value was being typed). While typing: digits and the decimal point,
        /// Back, Enter = take the nearest size, Esc = stop typing.
        /// </summary>
        public void Feed(InputEvt ev)
        {
            if (_views == null) return;

            if (ev.Kind == InputKind.Tab) { SwitchField(); return; }

            FieldView v = TypingView();
            if (v == null) return;

            switch (ev.Kind)
            {
                case InputKind.Char:
                    if (ev.Ch == '.' && v.Buffer.IndexOf('.') >= 0) break;
                    if (v.Buffer.Length < 7) v.Buffer += ev.Ch;
                    break;
                case InputKind.Back:
                    if (v.Buffer.Length > 0) v.Buffer = v.Buffer.Substring(0, v.Buffer.Length - 1);
                    break;
                case InputKind.Confirm:
                    CommitTyped(v);
                    return;
                case InputKind.Cancel:
                    StopTyping(v);
                    return;
            }
            UpdateValueText(v);
        }

        private FieldView TypingView()
        {
            foreach (FieldView v in _views) if (v.Typing) return v;
            return null;
        }

        private void SwitchField()
        {
            if (_views.Length < 2) return;
            FieldView typing = TypingView();
            bool wasTyping = typing != null;
            if (wasTyping) CommitTyped(typing);

            CloseAllLists();
            _active = (_active + 1) % _views.Length;
            if (wasTyping) StartTyping(_views[_active]);
            else StyleAll();
        }

        // ------------------------------------------------------------ show / hide
        /// <summary>Shows the bar at the top-centre of the view (screen pixels) with the given values.</summary>
        public void Show(SizeBarField[] fields, int viewLeft, int viewTop, int viewRight)
        {
            if (fields == null || fields.Length == 0 || fields.Length > 2) { Hide(); return; }
            try
            {
                EnsureWindow();
                ApplyTheme();

                if (!ReferenceEquals(fields, _lastFields))
                {
                    BuildFields(fields);
                    _lastFields = fields;
                }
                for (int i = 0; i < fields.Length; i++) SyncField(_views[i], fields[i]);

                if (!_visible)
                {
                    _w.Show();
                    _visible = true;
                    _lastX = _lastY = int.MinValue;
                }

                // centred in the view, the bar itself TopOffset below the view's top edge
                _root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                double scale = Scale();
                int winW = (int)Math.Round(_root.DesiredSize.Width * scale);
                int x = viewLeft + ((viewRight - viewLeft) - winW) / 2;
                int y = viewTop + (int)Math.Round((TopOffset - Shadow) * scale);
                if (x != _lastX || y != _lastY)
                {
                    Native.SetWindowPos(_hwnd, HWND_TOPMOST, x, y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE);
                    _lastX = x; _lastY = y;
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("[MepWizard] SizeBar.Show: " + ex.Message); }
        }

        public void Hide()
        {
            if (!_visible || _w == null) return;
            if (_views != null) foreach (FieldView v in _views) StopTyping(v);
            CloseAllLists();
            try { _w.Hide(); } catch { }
            _visible = false;
        }

        public void Close()
        {
            try { if (_w != null) _w.Close(); } catch { }
            _w = null; _visible = false; _views = null; _lastFields = null; _themeKey = null;
        }

        private double Scale()
        {
            try
            {
                EnsureWindow();
                return VisualTreeHelper.GetDpi(_w).DpiScaleX;
            }
            catch { return 1.0; }
        }

        // ------------------------------------------------------------ construction
        private void EnsureWindow()
        {
            if (_w != null) return;

            // icon: a round badge (diameter sign for one value, a rectangle for width x height)
            _iconText = new TextBlock
            {
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _icon = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(14),
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = _iconText
            };

            _fieldsHost = new Grid { VerticalAlignment = VerticalAlignment.Center };

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(_icon, 0);
            Grid.SetColumn(_fieldsHost, 1);
            row.Children.Add(_icon);
            row.Children.Add(_fieldsHost);

            _frame = new Border
            {
                MinWidth = MinBarWidth,
                Height = BarHeight,
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 0, 8, 0),
                Child = row,
                Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 2, Opacity = 0.35, Color = Colors.Black }
            };

            // the lists open here, under the bar (one at a time, placed under their drop-down)
            _listHost = new Grid();

            _root = new StackPanel { Margin = new Thickness(Shadow) };
            _root.Children.Add(_frame);
            _root.Children.Add(_listHost);

            _w = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ShowInTaskbar = false,
                ShowActivated = false,
                Topmost = true,
                ResizeMode = ResizeMode.NoResize,
                SizeToContent = SizeToContent.WidthAndHeight,
                Content = _root
            };

            _hwnd = new WindowInteropHelper(_w).EnsureHandle();
            int ex = Native.GetWindowLong(_hwnd, GWL_EXSTYLE);
            // tool window that never takes the focus (Revit keeps it); unlike the length tooltip it IS clickable
            Native.SetWindowLong(_hwnd, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
        }

        /// <summary>Builds the label + drop-down of every value (when the bar is shown for another element).</summary>
        private void BuildFields(SizeBarField[] fields)
        {
            _fieldsHost.Children.Clear();
            _fieldsHost.ColumnDefinitions.Clear();
            _listHost.Children.Clear();

            _views = new FieldView[fields.Length];
            for (int i = 0; i < fields.Length; i++)
            {
                _views[i] = CreateView(i, fields[i].Label);
                _listHost.Children.Add(_views[i].ListBorder);
            }

            // icon by the first value: diameter sign, percent for a slope alone, a rectangle for width x height
            string first = fields[0].Label;
            _iconText.Text = first == "Diameter" ? "\u00D8" : first == "Slope" ? "%" : "\u25AD";

            if (fields.Length == 1)
            {
                // label on the left, drop-down pushed to the right edge
                _fieldsHost.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                _fieldsHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                _fieldsHost.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Grid.SetColumn(_views[0].Label, 0);
                Grid.SetColumn(_views[0].Button, 2);
                _fieldsHost.Children.Add(_views[0].Label);
                _fieldsHost.Children.Add(_views[0].Button);
            }
            else
            {
                // Width [drop-down]   Height [drop-down]
                for (int i = 0; i < 4; i++) _fieldsHost.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                for (int i = 0; i < 2; i++)
                {
                    Grid.SetColumn(_views[i].Label, i * 2);
                    Grid.SetColumn(_views[i].Button, i * 2 + 1);
                    _fieldsHost.Children.Add(_views[i].Label);
                    _fieldsHost.Children.Add(_views[i].Button);
                }
            }

            _active = 0;
            StyleAll();
        }

        private FieldView CreateView(int index, string label)
        {
            var v = new FieldView { Index = index };

            v.Label = new TextBlock
            {
                Text = label,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(index > 0 ? FieldGap : 0, 0, 8, 0)
            };

            v.Value = new TextBlock
            {
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            // The text cursor: on the left while nothing is typed yet (the faded current size follows it) and on the right
            // of the typed text afterwards. Collapsed carets take no room and the field has a minimum width, so the field
            // never changes size when the cursor appears.
            v.CaretLeft = NewCaret(new Thickness(0, 0, 2, 0));
            v.CaretRight = NewCaret(new Thickness(2, 0, 0, 0));
            var fieldContent = new StackPanel { Orientation = Orientation.Horizontal, MinWidth = 64 };
            fieldContent.Children.Add(v.CaretLeft);
            fieldContent.Children.Add(v.Value);
            fieldContent.Children.Add(v.CaretRight);

            v.Field = new Border
            {
                Padding = new Thickness(12, 5, 8, 5),
                Background = Brushes.Transparent,
                Cursor = Cursors.IBeam,
                Child = fieldContent
            };
            v.Field.MouseLeftButtonUp += (s, e) => { StartTyping(v); e.Handled = true; };

            v.Sep = new Border { Width = 1, Margin = new Thickness(0, 6, 0, 6) };

            v.Chevron = new Path
            {
                Data = Geometry.Parse("M0,0 L5,5 L10,0"),
                StrokeThickness = 1.8,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                VerticalAlignment = VerticalAlignment.Center
            };
            v.ArrowZone = new Border
            {
                Padding = new Thickness(10, 5, 11, 5),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Child = v.Chevron
            };
            v.ArrowZone.MouseLeftButtonUp += (s, e) => { SetOpen(v, !v.Open); e.Handled = true; };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(v.Field, 0);
            Grid.SetColumn(v.Sep, 1);
            Grid.SetColumn(v.ArrowZone, 2);
            grid.Children.Add(v.Field);
            grid.Children.Add(v.Sep);
            grid.Children.Add(v.ArrowZone);

            v.Button = new Border
            {
                CornerRadius = new CornerRadius(9),
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center,
                Child = grid
            };
            v.Button.SizeChanged += (s, e) => { v.ListBorder.Width = v.Button.ActualWidth; };   // the list is as wide as its drop-down
            v.Button.MouseEnter += (s, e) => { v.ButtonHover = true; StyleView(v); };
            v.Button.MouseLeave += (s, e) => { v.ButtonHover = false; StyleView(v); };

            // the open list, right under the drop-down
            v.ItemsPanel = new StackPanel();
            v.Scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,   // the mouse wheel over the drop-down scrolls it
                MaxHeight = MaxVisibleItems * (ItemHeight + 1),
                Content = v.ItemsPanel
            };
            v.ListBorder = new Border
            {
                Width = 110,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 6, 0, 0),
                Padding = new Thickness(4),
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Visibility = Visibility.Collapsed,
                Child = v.Scroll,
                Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 2, Opacity = 0.35, Color = Colors.Black }
            };
            return v;
        }

        private static Border NewCaret(Thickness margin)
        {
            return new Border
            {
                Width = 1.5,
                Height = 16,
                Margin = margin,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
        }

        private void BuildItems(FieldView v, string[] items)
        {
            v.ItemsPanel.Children.Clear();
            v.ItemBorders = new Border[items.Length];
            v.ItemTexts = new TextBlock[items.Length];

            for (int i = 0; i < items.Length; i++)
            {
                int index = i;
                var text = new TextBlock { Text = items[i], FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
                var item = new Border
                {
                    Height = ItemHeight,
                    Margin = new Thickness(0, 0, 0, 1),
                    Padding = new Thickness(12, 0, 12, 0),
                    CornerRadius = new CornerRadius(7),
                    Background = Brushes.Transparent,   // needed so the whole row is clickable
                    Cursor = Cursors.Hand,
                    Child = text
                };
                item.MouseEnter += (s, e) => { v.Hover = index; StyleItem(v, index); };
                item.MouseLeave += (s, e) => { if (v.Hover == index) v.Hover = -1; StyleItem(v, index); };
                item.MouseLeftButtonUp += (s, e) => { e.Handled = true; Choose(v, index); };

                v.ItemBorders[i] = item;
                v.ItemTexts[i] = text;
                v.ItemsPanel.Children.Add(item);
            }
            RestyleItems(v);
        }

        /// <summary>Brings a value up to date with its field (new list, or another selected size).</summary>
        private void SyncField(FieldView v, SizeBarField f)
        {
            if (!ReferenceEquals(f.Texts, v.Texts))
            {
                StopTyping(v);
                BuildItems(v, f.Texts);
                v.Texts = f.Texts;
                v.Selected = -2;
                v.Hover = -1;
            }
            if (f.Selected != v.Selected)
            {
                v.Selected = f.Selected;
                UpdateValueText(v);
                RestyleItems(v);
                ScrollToSelected(v);
            }
        }

        // ------------------------------------------------------------ behaviour
        private void StartTyping(FieldView v)
        {
            _active = v.Index;
            foreach (FieldView o in _views) if (o != v) StopTyping(o);
            CloseAllLists();
            v.Typing = true;
            v.Buffer = "";
            UpdateValueText(v);
            StyleAll();
        }

        private void StopTyping(FieldView v)
        {
            if (!v.Typing) return;
            v.Typing = false;
            v.Buffer = "";
            UpdateValueText(v);
            StyleView(v);
        }

        private void CommitTyped(FieldView v)
        {
            double value;
            bool ok = double.TryParse(v.Buffer, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value > 0;
            StopTyping(v);
            if (!ok) return;
            Action<int, double> handler = Typed;
            if (handler != null) handler(v.Index, value);
        }

        /// <summary>The field shows what is typed; before the first key it shows the current size, faded.</summary>
        private void UpdateValueText(FieldView v)
        {
            string current = (v.Texts != null && v.Selected >= 0 && v.Selected < v.Texts.Length) ? v.Texts[v.Selected] : "";

            bool typedSomething = v.Typing && v.Buffer.Length > 0;
            v.CaretLeft.Visibility = (v.Typing && !typedSomething) ? Visibility.Visible : Visibility.Collapsed;
            v.CaretRight.Visibility = typedSomething ? Visibility.Visible : Visibility.Collapsed;

            if (typedSomething)
            {
                v.Value.Text = v.Buffer;
                v.Value.Opacity = 1;
            }
            else
            {
                v.Value.Text = current;
                v.Value.Opacity = v.Typing ? 0.35 : 1;
            }
        }

        private void SetOpen(FieldView v, bool open)
        {
            if (open)
            {
                _active = v.Index;
                foreach (FieldView o in _views) if (o != v) CloseList(o);
                StopTyping(v);
                PlaceList(v);
            }
            v.Open = open;
            v.ListBorder.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            if (open) ScrollToSelected(v);
            StyleAll();
        }

        private void CloseList(FieldView v)
        {
            v.Open = false;
            v.ListBorder.Visibility = Visibility.Collapsed;
            StyleView(v);
        }

        private void CloseAllLists()
        {
            if (_views == null) return;
            foreach (FieldView v in _views) CloseList(v);
        }

        /// <summary>Puts the list under its drop-down, with the same width.</summary>
        private void PlaceList(FieldView v)
        {
            try
            {
                double x = v.Button.TranslatePoint(new System.Windows.Point(0, 0), _frame).X;
                v.ListBorder.Margin = new Thickness(x, 6, 0, 0);
                if (v.Button.ActualWidth > 0) v.ListBorder.Width = v.Button.ActualWidth;
            }
            catch { }
        }

        private void Choose(FieldView v, int index)
        {
            _active = v.Index;
            CloseList(v);
            StyleAll();
            Action<int, int> handler = Chosen;
            if (handler != null) handler(v.Index, index);
        }

        private void ScrollToSelected(FieldView v)
        {
            if (!v.Open || v.Scroll == null || v.Selected < 0) return;
            v.Scroll.ScrollToVerticalOffset(Math.Max(0, (v.Selected - 2) * (ItemHeight + 1)));
        }

        // ------------------------------------------------------------ look
        private void ApplyTheme()
        {
            bool dark = Theme.IsDark;
            byte[] bg = Theme.BarBackgroundRgb, text = Theme.BarTextRgb, accent = Theme.BarAccentRgb;
            string key = dark + "|" + bg[0] + "," + bg[1] + "," + bg[2] + "|" + text[0] + "," + text[1] + "," + text[2] + "|" +
                         accent[0] + "," + accent[1] + "," + accent[2];
            if (key == _themeKey) return;
            _themeKey = key;

            Color cBg = Color.FromRgb(bg[0], bg[1], bg[2]);
            Color cText = Color.FromRgb(text[0], text[1], text[2]);
            Color cAccent = Color.FromRgb(accent[0], accent[1], accent[2]);

            _fg = Frozen(cText);
            _accent = Frozen(cAccent);
            _accentSoft = Frozen(Color.FromArgb(52, cAccent.R, cAccent.G, cAccent.B));
            _accentEdge = Frozen(Color.FromArgb(120, cAccent.R, cAccent.G, cAccent.B));
            _hoverBg = Frozen(Color.FromArgb(26, cText.R, cText.G, cText.B));
            _buttonBg = Frozen(Color.FromArgb(14, cText.R, cText.G, cText.B));
            _line = Frozen(Color.FromArgb(48, cText.R, cText.G, cText.B));
            _surface = Frozen(Color.FromArgb(246, cBg.R, cBg.G, cBg.B));

            _frame.Background = _surface;
            _frame.BorderBrush = _line;
            _icon.Background = _accentSoft;
            _iconText.Foreground = _accent;

            StyleAll();
        }

        private static Brush Frozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        private void StyleAll()
        {
            if (_views == null || _accent == null) return;
            foreach (FieldView v in _views)
            {
                StyleView(v);
                RestyleItems(v);
            }
        }

        private void StyleView(FieldView v)
        {
            if (_accent == null) return;

            v.Label.Foreground = _fg;
            v.Value.Foreground = _fg;
            v.Chevron.Stroke = _accent;
            v.CaretLeft.Background = _accent;
            v.CaretRight.Background = _accent;
            v.Sep.Background = _line;
            v.ListBorder.Background = _surface;
            v.ListBorder.BorderBrush = _line;

            bool engaged = v.ButtonHover || v.Open || v.Typing;
            bool isActive = _views != null && _views.Length > 1 && v.Index == _active;   // the value that + / - change
            v.Button.Background = engaged ? _hoverBg : _buttonBg;
            v.Button.BorderBrush = engaged ? _accent : (isActive ? _accentEdge : _line);

            // the arrow points up while the list is open
            v.Chevron.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
            v.Chevron.RenderTransform = new ScaleTransform(1, v.Open ? -1 : 1);
        }

        private void RestyleItems(FieldView v)
        {
            if (v.ItemBorders == null || _accent == null) return;
            for (int i = 0; i < v.ItemBorders.Length; i++) StyleItem(v, i);
        }

        private void StyleItem(FieldView v, int i)
        {
            if (v.ItemBorders == null || i < 0 || i >= v.ItemBorders.Length || _accent == null) return;
            bool selected = i == v.Selected, hovered = i == v.Hover;
            v.ItemBorders[i].Background = selected ? _accentSoft : (hovered ? _hoverBg : Brushes.Transparent);
            v.ItemTexts[i].Foreground = selected ? _accent : _fg;
            v.ItemTexts[i].FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
        }
    }
}
