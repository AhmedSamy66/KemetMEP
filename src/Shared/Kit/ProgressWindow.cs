using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using KemetUI;

namespace KemetKit
{
    /// <summary>
    /// The one progress window of the tab: title line, progress bar, detail line and Cancel, on the Kemet design system.
    /// A run works on Revit's thread (inside an ExternalEvent handler), so <see cref="Report"/> repaints the window itself between
    /// items and lets the Cancel click through. Built in code rather than XAML so the same file can be linked into every add-in
    /// (a linked XAML file would have to name its assembly in the theme URI). Use it through <see cref="ProgressRun"/>.
    /// </summary>
    internal sealed class ProgressWindow : Window, IProgressReporter
    {
        private const int RepaintIntervalMs = 100;
        private const string ThemeResourcePath = "UI/Design/KemetTheme.xaml";

        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly TextBlock _titleText = new TextBlock { Text = "Working" };
        private readonly ProgressBar _bar = new ProgressBar { Minimum = 0, Maximum = 100 };
        private readonly TextBlock _detailText = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly Button _cancelButton = new Button { Content = "Cancel", IsCancel = true };
        private long _lastRepaintMilliseconds = -RepaintIntervalMs;
        private bool _isClosingFromCode;

        /// <param name="title">Window title: the add-in's name, e.g. "Hangers".</param>
        /// <param name="itemName">What one step of the run is, for the title line: "Element 3 of 20".</param>
        public ProgressWindow(string title, string itemName, IntPtr revitMainWindowHandle)
        {
            ItemName = itemName;
            Title = title;
            Width = 440;
            MinWidth = 400;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;

            string assemblyName = typeof(ProgressWindow).Assembly.GetName().Name;
            Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/" + assemblyName + ";component/" + ThemeResourcePath, UriKind.Absolute)
            });
            SetResourceReference(StyleProperty, "Window.Kemet");
            Content = BuildContent();

            // Owner = Revit main window, light/dark palette, dark title bar: the same for every window of the tab.
            KemetTheme.Initialize(this, revitMainWindowHandle);

            _cancelButton.Click += (sender, args) => RequestCancel();
            Closing += OnClosing;
        }

        public string ItemName { get; private set; }

        public bool IsCancelled { get; private set; }

        public void Report(int done, int total, string text)
        {
            // Repaint only ~10 times a second, otherwise the UI work slows the real work down.
            long now = _clock.ElapsedMilliseconds;
            if (now - _lastRepaintMilliseconds < RepaintIntervalMs && done < total) return;
            _lastRepaintMilliseconds = now;

            _bar.Maximum = Math.Max(1, total);
            _bar.Value = done;
            if (!IsCancelled) _titleText.Text = ItemName + " " + done + " of " + total;
            _detailText.Text = text;
            ProcessPendingMessages();
        }

        /// <summary>Closes the window when the run is over (the title bar X only cancels).</summary>
        public void CloseWhenDone()
        {
            _isClosingFromCode = true;
            Close();
        }

        private UIElement BuildContent()
        {
            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // ---------------------------------------------------------------- content
            StackPanel content = new StackPanel();
            content.SetResourceReference(MarginProperty, "Thickness.Page");
            _titleText.SetResourceReference(StyleProperty, "Text.Heading");
            _bar.Margin = new Thickness(0, 12, 0, 0);
            _detailText.SetResourceReference(StyleProperty, "Text.Muted");
            _detailText.Margin = new Thickness(0, 8, 0, 0);
            content.Children.Add(_titleText);
            content.Children.Add(_bar);
            content.Children.Add(_detailText);
            Grid.SetRow(content, 0);
            root.Children.Add(content);

            // ---------------------------------------------------------------- footer
            Border footer = new Border { BorderThickness = new Thickness(0, 1, 0, 0) };
            footer.SetResourceReference(Border.BackgroundProperty, "Brush.Surface");
            footer.SetResourceReference(Border.BorderBrushProperty, "Brush.Border");
            footer.SetResourceReference(Border.PaddingProperty, "Thickness.Footer");

            DockPanel footerPanel = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(_cancelButton, Dock.Right);
            footerPanel.Children.Add(_cancelButton);

            TextBlock hint = new TextBlock
            {
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Text = "Cancel keeps what is done so far; one Undo reverts the whole run."
            };
            hint.SetResourceReference(StyleProperty, "Text.Caption");
            footerPanel.Children.Add(hint);

            footer.Child = footerPanel;
            Grid.SetRow(footer, 1);
            root.Children.Add(footer);
            return root;
        }

        private void OnClosing(object sender, CancelEventArgs e)
        {
            // Closed with the title bar X while the run is working: treat it as Cancel. ProgressRun closes the window at the end.
            if (!_isClosingFromCode)
            {
                e.Cancel = true;
                RequestCancel();
            }
        }

        private void RequestCancel()
        {
            IsCancelled = true;
            _cancelButton.IsEnabled = false;
            _titleText.Text = "Cancelling";
        }

        /// <summary>Lets WPF repaint and handle the Cancel click while the Revit API work is running on this thread.</summary>
        private static void ProcessPendingMessages()
        {
            DispatcherFrame frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,
                new DispatcherOperationCallback(delegate (object state)
                {
                    frame.Continue = false;
                    return null;
                }), null);
            Dispatcher.PushFrame(frame);
        }
    }
}
