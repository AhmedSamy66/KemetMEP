using System;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MepWizard.Config;

namespace MepWizard.UI
{
    /// <summary>
    /// The settings window. It edits a private copy of the settings; Apply / OK write it to the live settings
    /// (and the JSON file) and tell Revit to redraw, Cancel throws the changes away.
    /// The pages are generated from small helper calls so every row looks the same.
    /// </summary>
    public partial class SettingsWindow : Window
    {
        private static readonly string[] Sections = { "General", "Gizmo", "Branch", "Appearance", "Advanced", "Info" };
        private static readonly string[] ThemeChoices = { "Auto", "Light", "Dark" };

        private readonly Action _onApplied;
        private WizardSettings _work;

        public SettingsWindow(Action onApplied)
        {
            InitializeComponent();
            _onApplied = onApplied;
            _work = WizardConfig.Clone(WizardConfig.Current);

            ApplyPalette(RevitUiIsDark());

            foreach (string name in Sections)
                Nav.Items.Add(new ListBoxItem { Content = name, Style = (Style)FindResource("NavItem") });
            Nav.SelectedIndex = 0;
        }

        // ================================================================ footer buttons
        private void OnOk(object sender, RoutedEventArgs e)
        {
            if (!ApplyNow()) return;
            DialogResult = true;
            Close();
        }

        private void OnApply(object sender, RoutedEventArgs e) { ApplyNow(); }

        private void OnCancel(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void OnReset(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(this, "Reset every setting to its default value?\n(Nothing is saved until you press Apply or OK.)",
                                "MEP Wizard", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            _work = new WizardSettings();
            ShowSection(Nav.SelectedIndex);
        }

        private bool ApplyNow()
        {
            try
            {
                WizardConfig.Apply(_work);
                if (_onApplied != null) _onApplied();
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not apply the settings:\n" + ex.Message, "MEP Wizard",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
        }

        // ================================================================ navigation
        private void OnNavChanged(object sender, SelectionChangedEventArgs e)
        {
            if (Nav.SelectedIndex >= 0) ShowSection(Nav.SelectedIndex);
        }

        private void ShowSection(int index)
        {
            ContentHost.Children.Clear();
            switch (index)
            {
                case 0: BuildGeneral(); break;
                case 1: BuildGizmo(); break;
                case 2: BuildBranch(); break;
                case 3: BuildAppearance(); break;
                case 4: BuildAdvanced(); break;
                default: BuildInfo(); break;
            }
        }

        // ================================================================ pages
        private void BuildGeneral()
        {
            GeneralSettings g = _work.General;
            Title2("General", "Options shared by the Gizmo and Branch tools.");

            Panel mode = Card("Mode");
            AddToggle(mode, "Drain mode",
                      "Off = Normal: directions follow the element cross section. On = Drain (pipes only): true horizontal " +
                      "and vertical directions, and horizontal directions get a drain slope (see the Gizmo and Branch pages). " +
                      "Applies to Branch and Gizmo.",
                      () => g.DrainMode, v => g.DrainMode = v);

            Panel length = Card("Length");
            AddNumber(length, "Default length", "Length of a new element before you move the mouse or type a number.",
                      SettingLimits.DefaultLengthMm, 1, "mm", () => g.DefaultLengthMm, v => g.DefaultLengthMm = v, false);
            AddNumber(length, "Minimum length", "A new element is never shorter than this.",
                      SettingLimits.MinLengthMm, 1, "mm", () => g.MinLengthMm, v => g.MinLengthMm = v, false);

            Panel pick = Card("Picking");
            AddNumber(pick, "Pick radius", "How close the mouse must be to a tick or line to highlight it.",
                      SettingLimits.PickRadiusPx, 1, "px", () => g.PickRadiusPx, v => g.PickRadiusPx = v, true);

            Panel snap = Card("Snapping");
            Panel gridRow = AddToggle(snap, "Snap to grid", "Round the length to a multiple of the grid size.",
                                      () => g.SnapToGrid, v => g.SnapToGrid = v);
            Panel gridSize = AddNumber(snap, "Grid size", null, SettingLimits.GridSnapMm, 1, "mm",
                                       () => g.GridSnapMm, v => g.GridSnapMm = v, false);
            Link(gridRow, gridSize);

            Panel elemRow = AddToggle(snap, "Snap to element ends", "Align with the ends of nearby elements and with their elevation.",
                                      () => g.SnapToElements, v => g.SnapToElements = v);
            Panel elemPx = AddNumber(snap, "Snap distance", "How close (on screen) the length must be before it snaps.",
                                     SettingLimits.ElementSnapPx, 1, "px", () => g.ElementSnapPx, v => g.ElementSnapPx = v, true);
            Panel elemLat = AddNumber(snap, "Search distance", "Only element ends this close to the direction line are considered.",
                                      SettingLimits.ElementSnapLateralM, 1, "m", () => g.ElementSnapLateralM, v => g.ElementSnapLateralM = v, false);
            Link(elemRow, elemPx, elemLat);
        }

        private void BuildGizmo()
        {
            GizmoSettings z = _work.Gizmo;
            Title2("Gizmo", "The angle protractor shown at the free connectors of the selected elements.");

            Panel startup = Card("Startup");
            AddToggle(startup, "Gizmo ON when Revit starts",
                      "The state of the Gizmo when Revit opens. The Gizmo button in the ribbon still switches it on and off " +
                      "during the session; this only sets how it starts.",
                      () => z.EnabledAtStartup, v => z.EnabledAtStartup = v);

            Panel create = Card("New element");
            AddToggle(create, "Select the new element", "Select the new element after it is created (the gizmo then moves to it).",
                      () => z.SelectNewElement, v => z.SelectNewElement = v);

            Panel drain = Card("Drain mode");
            AddNumber(drain, "Default drain slope",
                      "The slope of the horizontal directions (1 = 1 %). The Gizmo first takes the slope of the nearest pipe on the " +
                      "same line whose slope is between 0 % and 10 %; this value is only used when there is no such pipe.",
                      SettingLimits.DefaultDrainSlopePercent, 0.1, "%", () => z.DefaultDrainSlopePercent, v => z.DefaultDrainSlopePercent = v, true);
            AddToggle(drain, "Respect the drain slope",
                      "In Drain mode, show only the half of the gizmo that matches the pipe slope: the upper half at the high " +
                      "end of a sloped pipe, the lower half at the low end. Vertical and flat pipes are not affected.",
                      () => z.RespectDrainSlope, v => z.RespectDrainSlope = v);

            Panel look = Card("Appearance");
            AddNumber(look, "Size on screen", "Radius of the protractor in pixels.",
                      SettingLimits.GizmoRadiusPx, 5, "px", () => z.GizmoRadiusPx, v => z.GizmoRadiusPx = v, true);
            AddNumber(look, "Angle step", "Angle between two ticks.",
                      SettingLimits.AngleStepDeg, 5, "deg", () => z.AngleStepDeg, v => z.AngleStepDeg = v, true);
            AddNumber(look, "Major tick every", "Longer tick every N degrees.",
                      SettingLimits.MajorStepDeg, 5, "deg", () => z.MajorStepDeg, v => z.MajorStepDeg = v, true);
        }

        private void BuildBranch()
        {
            BranchSettings b = _work.Branch;
            Title2("Branch", "The radial gizmo shown on the element you picked.");

            Panel drain = Card("Drain mode");
            AddNumber(drain, "Default drain slope",
                      "The slope the sloped lines start with in Drain mode (1 = 1 %). You can change it for a single branch in the size bar.",
                      SettingLimits.DefaultDrainSlopePercent, 0.1, "%", () => b.DefaultDrainSlopePercent, v => b.DefaultDrainSlopePercent = v, true);

            Panel wheel = Card("Size bar");
            AddToggle(wheel, "Show the size bar",
                      "When you pick an element, a bar at the top of the view lets you choose the size of the new branch: " +
                      "Diameter for a pipe (its size and all smaller ones) or a round duct, Width and Height for a rectangular duct " +
                      "or a cable tray (all sizes). Pick a size in a drop-down, or click a value and type one (the nearest size is " +
                      "selected when you press Enter), or press + / - (Tab switches between the values), or scroll the mouse " +
                      "wheel over a drop-down. In Drain mode a pipe also gets a Slope value (the slopes of the project's pipe settings, " +
                      "starting at the default drain slope above). The bar disappears once you choose a direction.",
                      () => b.ShowSizePicker, v => b.ShowSizePicker = v);

            Panel create = Card("New element");
            AddToggle(create, "Select the new element", "Select the new branch after it is created.",
                      () => b.SelectNewElement, v => b.SelectNewElement = v);

            Panel pick = Card("Picking");
            AddToggle(pick, "Select the picked element",
                      "Revit orbits (Shift + middle-drag) around the selected element, so the 3D view pivots around the " +
                      "element you picked instead of the middle of the model.",
                      () => b.SelectPickedElement, v => b.SelectPickedElement = v);

            Panel look = Card("Appearance");
            AddNumber(look, "Ring size", "Ring radius as a multiple of the element radius.",
                      SettingLimits.RingScale, 0.05, "x", () => b.RingScale, v => b.RingScale = v, true);
            AddNumber(look, "Line length", "Length of every direction line as a multiple of the element diameter.",
                      SettingLimits.SpokeLengthDiameters, 0.1, "x", () => b.SpokeLengthDiameters, v => b.SpokeLengthDiameters = v, true);
            AddNumber(look, "Minimum ring size", "Smallest ring radius on screen, so small elements stay easy to hover.",
                      SettingLimits.MinRingPx, 1, "px", () => b.MinRingPx, v => b.MinRingPx = v, true);
            AddNumber(look, "Line thickness", "Thickness of the ring and the lines on screen.",
                      SettingLimits.LinePx, 0.5, "px", () => b.LinePx, v => b.LinePx = v, true);
        }

        private void BuildAppearance()
        {
            GeneralSettings g = _work.General;
            BranchSettings b = _work.Branch;
            Title2("Appearance", "Colours are written as #RRGGBB.");

            Panel theme = Card("Theme");
            AddChoice(theme, "Theme", "Auto picks light or dark colours from the Revit view background. Applies to Gizmo and Branch.",
                      ThemeChoices, () => g.Theme, v => g.Theme = v);

            // ---- Gizmo
            SectionHeading("Gizmo");
            string[] names = { "Cross-section ring", "Vertical half ring", "Horizontal half ring" };

            Panel dark = Card("Colours on dark backgrounds");
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                AddColor(dark, names[k], () => g.DarkRingColors[k], v => g.DarkRingColors[k] = v);
            }

            Panel light = Card("Colours on light backgrounds");
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                AddColor(light, names[k], () => g.LightRingColors[k], v => g.LightRingColors[k] = v);
            }

            // ---- Branch
            SectionHeading("Branch");
            Panel branch = Card("Ring and lines");
            AddColor(branch, "On dark backgrounds", () => b.LineColorDark, v => b.LineColorDark = v);
            AddColor(branch, "On light backgrounds", () => b.LineColorLight, v => b.LineColorLight = v);

            Panel highlight = Card("Highlight (hovered line and preview)");
            AddColor(highlight, "On dark backgrounds", () => b.HighlightColorDark, v => b.HighlightColorDark = v);
            AddColor(highlight, "On light backgrounds", () => b.HighlightColorLight, v => b.HighlightColorLight = v);

            // ---- Size bar
            SectionHeading("Size bar");
            Panel barDark = Card("Colours on dark backgrounds");
            AddColor(barDark, "Background", () => b.BarBackgroundDark, v => b.BarBackgroundDark = v);
            AddColor(barDark, "Text", () => b.BarTextDark, v => b.BarTextDark = v);
            AddColor(barDark, "Accent (icon, arrow, selected size)", () => b.BarAccentDark, v => b.BarAccentDark = v);

            Panel barLight = Card("Colours on light backgrounds");
            AddColor(barLight, "Background", () => b.BarBackgroundLight, v => b.BarBackgroundLight = v);
            AddColor(barLight, "Text", () => b.BarTextLight, v => b.BarTextLight = v);
            AddColor(barLight, "Accent (icon, arrow, selected size)", () => b.BarAccentLight, v => b.BarAccentLight = v);
        }

        /// <summary>A heading that starts a group of cards inside one page.</summary>
        private void SectionHeading(string text)
        {
            ContentHost.Children.Add(new TextBlock
            {
                Text = text,
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(20, 16, 0, 4)
            });
        }

        private void BuildAdvanced()
        {
            GeneralSettings g = _work.General;
            Title2("Advanced", "Only change these if something does not look right.");

            Panel adv = Card("Rendering");
            AddToggle(adv, "Strict camera check",
                      "Skip drawing frames whose camera does not match the view (they happen right after the layout changes). " +
                      "Turn this off if the gizmo never shows up.",
                      () => g.StrictCameraCheck, v => g.StrictCameraCheck = v);

            Panel file = Card("Settings file");
            Panel right = NewRow(file, "Location", WizardConfig.FilePath);
            var open = new Button { Content = "Open folder", Style = (Style)FindResource("GhostButton"), Margin = new Thickness(0) };
            open.Click += (s, e) =>
            {
                try
                {
                    System.IO.Directory.CreateDirectory(WizardConfig.Folder);
                    Process.Start(new ProcessStartInfo("explorer.exe", "\"" + WizardConfig.Folder + "\"") { UseShellExecute = true });
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, "MEP Wizard"); }
            };
            right.Children.Add(open);
        }

        private void BuildInfo()
        {
            Version version = typeof(SettingsWindow).Assembly.GetName().Version;
            Title2("Info", "About MEP Wizard.");

            Panel about = Card("About");
            NewRow(about, "MEP Wizard " + version.ToString(3),
                   "One Revit add-in that speeds up drawing pipes, ducts, conduits and cable trays: choose a direction and a " +
                   "length on screen and the new element is created and connected for you.");

            Panel tools = Card("What it does");
            NewRow(tools, "Gizmo",
                   "Select a pipe, duct, conduit or cable tray and an angle protractor appears at its free end. Click a direction, " +
                   "set the length with the mouse (with snapping) or by typing it, and the new element is created with an elbow.");
            NewRow(tools, "Branch",
                   "Pick a point on a pipe, duct or cable tray, then choose a direction and a length: a branch is created with a " +
                   "tee or a takeoff (an angled tee where needed).");
            NewRow(tools, "Size bar",
                   "Chooses the size of the new branch before you pick a direction: Diameter for pipes, Width and Height for " +
                   "ducts and cable trays, and the Slope in Drain mode.");
            NewRow(tools, "Drain mode",
                   "For pipes: true horizontal and vertical directions, with the drain slope on the horizontal ones.");

            Panel credits = Card("Credits");
            NewRow(credits, "Ahmed Samy", "Developer");
            NewRow(credits, "Claude Sonnet 5.5", "AI assistant (Anthropic) that helped develop the add-in");
        }

        // ================================================================ row builders
        private void Title2(string title, string subtitle)
        {
            var t = new TextBlock { Text = title, FontSize = 20, FontWeight = FontWeights.SemiBold, Margin = new Thickness(20, 0, 0, 2) };
            var s = new TextBlock { Text = subtitle, Margin = new Thickness(20, 0, 0, 16), TextWrapping = TextWrapping.Wrap };
            s.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            ContentHost.Children.Add(t);
            ContentHost.Children.Add(s);
        }

        /// <summary>A rounded card with a small heading; rows are added to the returned panel.</summary>
        private Panel Card(string heading)
        {
            var h = new TextBlock { Text = heading.ToUpperInvariant(), FontSize = 11, FontWeight = FontWeights.SemiBold, Margin = new Thickness(22, 8, 0, 6) };
            h.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            ContentHost.Children.Add(h);

            var rows = new StackPanel();
            var card = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(20, 0, 0, 12),
                Child = rows
            };
            card.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
            card.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
            ContentHost.Children.Add(card);
            return rows;
        }

        /// <summary>One row: label (+ hint) on the left, the returned panel on the right for the control.</summary>
        private Panel NewRow(Panel card, string label, string hint)
        {
            if (card.Children.Count > 0)
            {
                var sep = new Border { Height = 1, Margin = new Thickness(16, 0, 16, 0) };
                sep.SetResourceReference(Border.BackgroundProperty, "BorderBrush");
                card.Children.Add(sep);
            }

            var grid = new Grid { Margin = new Thickness(16, 12, 16, 12) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            left.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            if (!string.IsNullOrEmpty(hint))
            {
                var h = new TextBlock { Text = hint, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
                h.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
                left.Children.Add(h);
            }
            Grid.SetColumn(left, 0);

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(right, 1);

            grid.Children.Add(left);
            grid.Children.Add(right);
            card.Children.Add(grid);
            return right;
        }

        /// <summary>Number row: optional slider + a text box that accepts typed values, clamped to the range.</summary>
        private Panel AddNumber(Panel card, string label, string hint, ValueRange range, double step, string unit,
                                Func<double> get, Action<double> set, bool withSlider)
        {
            Panel right = NewRow(card, label, hint);

            Slider slider = null;
            if (withSlider)
            {
                slider = new Slider
                {
                    Minimum = range.Min,
                    Maximum = range.Max,
                    Value = Math.Max(range.Min, Math.Min(range.Max, get())),
                    Width = 170,
                    SmallChange = step,
                    LargeChange = step * 5,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 12, 0)
                };
                right.Children.Add(slider);
            }

            var box = new TextBox { Width = 76, Text = Format(get()), Style = (Style)FindResource("FieldBox"), HorizontalContentAlignment = HorizontalAlignment.Right };
            right.Children.Add(box);

            var unitText = new TextBlock { Text = unit, Width = 30, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            unitText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            right.Children.Add(unitText);

            bool busy = false;

            if (slider != null)
            {
                slider.ValueChanged += (s, e) =>
                {
                    if (busy) return;
                    busy = true;
                    double v = Math.Round(slider.Value / step) * step;
                    v = Math.Max(range.Min, Math.Min(range.Max, v));
                    set(v);
                    box.Text = Format(v);
                    busy = false;
                };
            }

            Action commit = () =>
            {
                double v;
                if (TryParse(box.Text, out v))
                {
                    v = Math.Max(range.Min, Math.Min(range.Max, v));
                    busy = true;
                    set(v);
                    if (slider != null) slider.Value = v;
                    busy = false;
                }
                box.Text = Format(get());   // shows the clamped value, or restores the old one when the text was invalid
            };
            box.LostFocus += (s, e) => commit();
            box.KeyDown += (s, e) => { if (e.Key == Key.Enter) { commit(); box.SelectAll(); } };

            return right;
        }

        /// <summary>On / off switch row. Returns the right-hand panel (use with <see cref="Link"/>).</summary>
        private Panel AddToggle(Panel card, string label, string hint, Func<bool> get, Action<bool> set)
        {
            Panel right = NewRow(card, label, hint);
            var cb = new CheckBox { IsChecked = get(), Style = (Style)FindResource("SwitchStyle"), VerticalAlignment = VerticalAlignment.Center };
            cb.Checked += (s, e) => set(true);
            cb.Unchecked += (s, e) => set(false);
            right.Children.Add(cb);
            right.Tag = cb;
            return right;
        }

        /// <summary>The dependent rows are only enabled while the switch is on.</summary>
        private static void Link(Panel toggleRow, params Panel[] dependents)
        {
            var cb = (CheckBox)toggleRow.Tag;
            Action update = () =>
            {
                foreach (Panel p in dependents) p.IsEnabled = cb.IsChecked == true;
            };
            cb.Checked += (s, e) => update();
            cb.Unchecked += (s, e) => update();
            update();
        }

        private Panel AddChoice(Panel card, string label, string hint, string[] items, Func<string> get, Action<string> set)
        {
            Panel right = NewRow(card, label, hint);
            string group = Guid.NewGuid().ToString("N");
            string current = get();
            string selected = Array.Find(items, x => string.Equals(x, current, StringComparison.OrdinalIgnoreCase)) ?? items[0];

            foreach (string item in items)
            {
                string value = item;
                var rb = new RadioButton
                {
                    Content = value,
                    GroupName = group,
                    IsChecked = value == selected,
                    Style = (Style)FindResource("SegmentStyle")
                };
                rb.Checked += (s, e) => set(value);
                right.Children.Add(rb);
            }
            return right;
        }

        /// <summary>Colour row: swatch + #RRGGBB text box.</summary>
        private Panel AddColor(Panel card, string label, Func<string> get, Action<string> set)
        {
            Panel right = NewRow(card, label, null);

            var swatch = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 10, 0)
            };
            swatch.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");

            var box = new TextBox { Width = 92, MaxLength = 7, CharacterCasing = CharacterCasing.Upper, Style = (Style)FindResource("FieldBox") };

            Action<string> show = hex =>
            {
                System.Windows.Media.Color c;
                if (TryParseColor(hex, out c)) swatch.Background = new SolidColorBrush(c);
                box.Text = hex;
            };
            show(get());

            Action commit = () =>
            {
                System.Windows.Media.Color c;
                string text = box.Text.Trim();
                if (!text.StartsWith("#")) text = "#" + text;
                if (TryParseColor(text, out c)) set(text.ToUpperInvariant());
                show(get());
            };
            box.LostFocus += (s, e) => commit();
            box.KeyDown += (s, e) => { if (e.Key == Key.Enter) { commit(); box.SelectAll(); } };

            right.Children.Add(swatch);
            right.Children.Add(box);
            return right;
        }

        // ================================================================ helpers
        private static string Format(double v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }

        private static bool TryParse(string text, out double v)
        {
            text = (text ?? "").Trim().Replace(',', '.');
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }

        private static bool TryParseColor(string hex, out System.Windows.Media.Color color)
        {
            color = default(System.Windows.Media.Color);
            if (string.IsNullOrWhiteSpace(hex)) return false;
            hex = hex.Trim().TrimStart('#');
            if (hex.Length != 6) return false;
            try
            {
                color = System.Windows.Media.Color.FromRgb(
                    Convert.ToByte(hex.Substring(0, 2), 16),
                    Convert.ToByte(hex.Substring(2, 2), 16),
                    Convert.ToByte(hex.Substring(4, 2), 16));
                return true;
            }
            catch { return false; }
        }

        // ================================================================ window theme
        /// <summary>Follows the Revit UI theme. Read through reflection so older Revit builds still load.</summary>
        private static bool RevitUiIsDark()
        {
            try
            {
                Type t = typeof(Autodesk.Revit.UI.UIApplication).Assembly.GetType("Autodesk.Revit.UI.UIThemeManager");
                if (t == null) return false;
                System.Reflection.PropertyInfo p = t.GetProperty("CurrentTheme");
                object v = p == null ? null : p.GetValue(null, null);
                return v != null && v.ToString().IndexOf("Dark", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch { return false; }
        }

        private void ApplyPalette(bool dark)
        {
            if (!dark) return;   // the XAML already holds the light palette
            SetBrush("BgBrush", "#1E1F22");
            SetBrush("SurfaceBrush", "#2B2D31");
            SetBrush("FieldBrush", "#1E1F22");
            SetBrush("BorderBrush", "#3C3F45");
            SetBrush("TextBrush", "#E6E6E6");
            SetBrush("MutedBrush", "#9AA0A6");
            SetBrush("AccentBrush", "#4C8DFF");
            SetBrush("HoverBrush", "#35373C");
            SetBrush("NavSelBrush", "#2F3B52");
            SetBrush("TrackBrush", "#555A62");
        }

        private void SetBrush(string key, string hex)
        {
            System.Windows.Media.Color c;
            if (TryParseColor(hex, out c)) Resources[key] = new SolidColorBrush(c);
        }
    }
}
