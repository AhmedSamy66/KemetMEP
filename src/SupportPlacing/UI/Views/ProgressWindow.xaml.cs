using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using KemetUI;
using SupportPlacing.Helpers;
using SupportPlacing.Services;

namespace SupportPlacing.UI.Views
{
    /// <summary>
    /// Small modeless window with a progress bar and a Cancel button, shown while a run is working.
    /// The run itself happens on Revit's thread (inside the command), so the window repaints itself between elements.
    /// </summary>
    internal partial class ProgressWindow : Window, IProgressReporter
    {
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private long _lastRepaintMilliseconds = -SupportConstants.ProgressRepaintIntervalMs;
        private bool _isClosingFromCode;

        public ProgressWindow(IntPtr revitMainWindowHandle)
        {
            InitializeComponent();

            // Owner = Revit main window, light/dark palette, dark title bar: the same for every window of the tab.
            KemetTheme.Initialize(this, revitMainWindowHandle);

            Closing += OnClosing;
        }

        public bool IsCancelled { get; private set; }

        public void Report(int done, int total, string text)
        {
            // repaint only ~10 times a second, otherwise the UI work slows the real work down
            long now = _clock.ElapsedMilliseconds;
            if (now - _lastRepaintMilliseconds < SupportConstants.ProgressRepaintIntervalMs && done < total) return;
            _lastRepaintMilliseconds = now;

            Bar.Maximum = Math.Max(1, total);
            Bar.Value = done;
            if (!IsCancelled) TitleText.Text = "Element " + done + " of " + total;
            DetailText.Text = text;
            ProcessPendingMessages();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            RequestCancel();
        }

        private void OnClosing(object sender, CancelEventArgs e)
        {
            // Closed with the title bar X while the run is working: treat it as Cancel. The command closes the window itself at the end.
            if (!_isClosingFromCode)
            {
                e.Cancel = true;
                RequestCancel();
            }
        }

        /// <summary>Closes the window when the run is over (the title bar X only cancels).</summary>
        public void CloseWhenDone()
        {
            _isClosingFromCode = true;
            Close();
        }

        private void RequestCancel()
        {
            IsCancelled = true;
            CancelButton.IsEnabled = false;
            TitleText.Text = "Cancelling";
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
