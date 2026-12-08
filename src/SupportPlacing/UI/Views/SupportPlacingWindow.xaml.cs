using System;
using System.ComponentModel;
using System.Windows;
using KemetUI;
using SupportPlacing.UI.ViewModels;

namespace SupportPlacing.UI.Views
{
    /// <summary>
    /// The main window, modeless: Revit stays usable while it is open (change the selection, then Create again).
    /// All logic is in <see cref="SupportPlacingViewModel"/>; this class only wires the window.
    /// </summary>
    internal partial class SupportPlacingWindow : Window
    {
        private readonly SupportPlacingViewModel _viewModel;

        public SupportPlacingWindow(SupportPlacingViewModel viewModel, IntPtr revitMainWindowHandle)
        {
            InitializeComponent();

            _viewModel = viewModel;
            DataContext = viewModel;

            // Owner = Revit main window, light/dark palette, dark title bar: the same for every window of the tab.
            KemetTheme.Initialize(this, revitMainWindowHandle);

            Closing += OnClosing;
        }

        private void OnClosing(object sender, CancelEventArgs e)
        {
            // A run is queued or working inside Revit: the window must stay until it reports back.
            if (_viewModel.IsBusy) e.Cancel = true;
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            // IsCancel only closes modal windows by itself; Esc and the button both end up here.
            Close();
        }
    }
}
