using System;
using System.Windows;
using KemetUI;
using SprinklersCounter.UI.ViewModels;

namespace SprinklersCounter.UI.Views
{
    /// <summary>
    /// Sprinkler count window (modeless: Revit stays usable while it is open). Look and feel comes from the Kemet design system;
    /// code-behind only does what a view must. The same window shows each new result: <see cref="SetViewModel"/> swaps the content.
    /// </summary>
    internal partial class SprinklerCountWindow : Window
    {
        private SprinklerCountViewModel _viewModel;

        public SprinklerCountWindow(SprinklerCountViewModel viewModel, IntPtr revitMainWindowHandle)
        {
            InitializeComponent();
            SetViewModel(viewModel);

            // Owner = Revit main window, light/dark palette, dark title bar: the same for every window of the tab.
            KemetTheme.Initialize(this, revitMainWindowHandle);
        }

        /// <summary>Shows another result in this window.</summary>
        public void SetViewModel(SprinklerCountViewModel viewModel)
        {
            if (_viewModel != null) _viewModel.CloseRequested -= OnCloseRequested;

            _viewModel = viewModel;
            _viewModel.CloseRequested += OnCloseRequested;
            DataContext = viewModel;
        }

        private void OnCloseRequested(object sender, EventArgs e)
        {
            Close();
        }
    }
}
