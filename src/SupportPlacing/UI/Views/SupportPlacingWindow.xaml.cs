using System;
using System.Windows;
using KemetUI;
using SupportPlacing.UI.ViewModels;

namespace SupportPlacing.UI.Views
{
    /// <summary>The main (modal) dialog. All logic is in <see cref="SupportPlacingViewModel"/>; this class only wires the window.</summary>
    internal partial class SupportPlacingWindow : Window
    {
        public SupportPlacingWindow(SupportPlacingViewModel viewModel, IntPtr revitMainWindowHandle)
        {
            InitializeComponent();

            DataContext = viewModel;

            // Owner = Revit main window, light/dark palette, dark title bar: the same for every window of the tab.
            KemetTheme.Initialize(this, revitMainWindowHandle);

            viewModel.CloseRequested += accepted => DialogResult = accepted;
        }
    }
}
