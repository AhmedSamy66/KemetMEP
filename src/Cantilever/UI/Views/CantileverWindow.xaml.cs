using System;
using System.ComponentModel;
using System.Windows;
using Cantilever.UI.ViewModels;
using KemetUI;

namespace Cantilever.UI.Views
{
    /// <summary>
    /// The main window, modeless: Revit stays usable while it is open (change the selection, then Place supports again).
    /// All logic is in <see cref="CantileverViewModel"/>; this class only wires the window and hides it while a pick runs.
    /// </summary>
    internal partial class CantileverWindow : Window
    {
        private readonly CantileverViewModel _viewModel;

        public CantileverWindow(CantileverViewModel viewModel, IntPtr revitMainWindowHandle)
        {
            InitializeComponent();

            _viewModel = viewModel;
            DataContext = viewModel;

            // Owner = Revit main window, light/dark palette, dark title bar: the same for every window of the tab.
            KemetTheme.Initialize(this, revitMainWindowHandle);

            // The window would cover the view the user has to pick in, so it hides while a pick is running.
            _viewModel.PickingStarted += (sender, args) => Hide();
            _viewModel.PickingFinished += (sender, args) =>
            {
                Show();
                Activate();
            };

            Closing += OnClosing;
        }

        private void OnClosing(object sender, CancelEventArgs e)
        {
            // A run or a pick is queued or working inside Revit: the window must stay until it reports back.
            if (_viewModel.IsBusy) e.Cancel = true;
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            // IsCancel only closes modal windows by itself; Esc and the button both end up here.
            Close();
        }
    }
}
