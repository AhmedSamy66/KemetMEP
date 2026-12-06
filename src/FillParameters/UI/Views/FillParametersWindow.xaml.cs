using System;
using System.ComponentModel;
using System.IO;
using System.Windows;
using FillParameters.UI.ViewModels;
using KemetUI;

namespace FillParameters.UI.Views
{
    /// <summary>Modeless window of the add-in. Look and feel come from the Kemet design system; code-behind only does what a view must: theme/owner, hide while picking, file dialog.</summary>
    internal partial class FillParametersWindow : Window
    {
        private readonly FillParametersViewModel _viewModel;

        public FillParametersWindow(FillParametersViewModel viewModel, IntPtr revitMainWindowHandle)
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
            Closed += (sender, args) => _viewModel.SaveSettings();
        }

        private void OnClosing(object sender, CancelEventArgs e)
        {
            // An operation is running inside Revit: closing now would pull the window away from under it.
            if (_viewModel.IsBusy)
            {
                e.Cancel = true;
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void BrowseCsvButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Select the CSV file",
                Filter = "CSV files (*.csv;*.txt)|*.csv;*.txt|All files (*.*)|*.*",
                CheckFileExists = true
            };

            string currentFolder = GetFolderOrNull(_viewModel.CsvFilePath);
            if (currentFolder != null)
            {
                dialog.InitialDirectory = currentFolder;
            }

            if (dialog.ShowDialog(this) == true)
            {
                _viewModel.LoadCsvFile(dialog.FileName);
            }
        }

        private static string GetFolderOrNull(string filePath)
        {
            try
            {
                string folder = string.IsNullOrWhiteSpace(filePath) ? null : Path.GetDirectoryName(filePath.Trim());
                return folder != null && Directory.Exists(folder) ? folder : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
