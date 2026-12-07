using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using KemetUI;
using MepWizard.UI.ViewModels;

namespace MepWizard.UI.Views
{
    /// <summary>
    /// Settings window of MEP Wizard. Look and feel come from the Kemet design system; the code-behind only does what a view
    /// must: theme/owner, closing on OK, Enter in a text box and scrolling a new page to the top.
    /// </summary>
    internal partial class SettingsWindow : Window
    {
        private readonly SettingsViewModel _viewModel;

        public SettingsWindow(SettingsViewModel viewModel, IntPtr revitMainWindowHandle)
        {
            InitializeComponent();

            _viewModel = viewModel;
            DataContext = viewModel;

            // Owner = Revit main window, light/dark palette, dark title bar: the same for every window of the tab.
            KemetTheme.Initialize(this, revitMainWindowHandle);

            _viewModel.CloseRequested += OnCloseRequested;
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            PreviewKeyDown += OnPreviewKeyDown;
            Closed += (sender, args) =>
            {
                _viewModel.CloseRequested -= OnCloseRequested;
                _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            };
        }

        private void OnCloseRequested(object sender, bool dialogResult)
        {
            DialogResult = dialogResult;
        }

        private void OnViewModelPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SettingsViewModel.SelectedPage)) PageScroller.ScrollToTop();
        }

        /// <summary>
        /// Enter inside a value box commits that value (and selects it) instead of pressing OK, as the fields are
        /// otherwise committed when they lose focus.
        /// </summary>
        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;

            var textBox = e.OriginalSource as TextBox;
            if (textBox == null) return;

            BindingExpression binding = textBox.GetBindingExpression(TextBox.TextProperty);
            if (binding != null) binding.UpdateSource();
            textBox.SelectAll();
            e.Handled = true;
        }
    }
}
