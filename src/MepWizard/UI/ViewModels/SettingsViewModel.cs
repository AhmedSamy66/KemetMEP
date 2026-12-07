using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using KemetUI;
using KemetUI.Mvvm;
using MepWizard.Config;

namespace MepWizard.UI.ViewModels
{
    /// <summary>
    /// The settings window. It edits a private copy of the settings; Apply / OK write it to the live settings
    /// (and the settings file) and tell Revit to redraw, Cancel throws the changes away.
    /// Messages are shown inline in the window (no message boxes).
    /// </summary>
    internal sealed class SettingsViewModel : ViewModelBase
    {
        private readonly Action _onApplied;
        private readonly ChoiceSettingViewModel _windowThemeRow;
        private readonly RelayCommand _undoResetCommand;

        private WizardSettings _work;
        private WizardSettings _beforeReset;
        private string _windowTheme;
        private IReadOnlyList<SettingsPageViewModel> _pages;
        private SettingsPageViewModel _selectedPage;
        private string _message;
        private bool _isErrorMessage;

        /// <param name="onApplied">Called after the settings were applied, so the tools redraw with the new values.</param>
        public SettingsViewModel(Action onApplied)
        {
            _onApplied = onApplied;
            _work = WizardConfig.Clone(WizardConfig.Current);
            _windowTheme = KemetTheme.LoadMode().ToString();

            _windowThemeRow = new ChoiceSettingViewModel("Window theme",
                "Light or dark look of every Kemet MEP window. Auto follows the Revit theme. Takes effect the next time a window opens.",
                Enum.GetNames(typeof(ThemeMode)), () => _windowTheme, v => _windowTheme = v);

            OkCommand = new RelayCommand(Ok);
            ApplyCommand = new RelayCommand(() => ApplyNow(true));
            ResetCommand = new RelayCommand(ResetToDefaults);
            _undoResetCommand = new RelayCommand(UndoReset, () => _beforeReset != null);
            OpenSettingsFolderCommand = new RelayCommand(OpenSettingsFolder);
            DismissMessageCommand = new RelayCommand(ClearMessage);

            BuildPages(0);
        }

        /// <summary>Raised when the window should close; the argument is the dialog result.</summary>
        public event EventHandler<bool> CloseRequested;

        public IReadOnlyList<SettingsPageViewModel> Pages
        {
            get { return _pages; }
            private set { SetProperty(ref _pages, value); }
        }

        public SettingsPageViewModel SelectedPage
        {
            get { return _selectedPage; }
            set { SetProperty(ref _selectedPage, value); }
        }

        // ---------------------------------------------------------------- inline message (InfoBar)
        public string Message
        {
            get { return _message; }
            private set
            {
                if (!SetProperty(ref _message, value)) return;
                OnPropertyChanged(nameof(InfoMessageVisibility));
                OnPropertyChanged(nameof(ErrorMessageVisibility));
            }
        }

        public Visibility InfoMessageVisibility { get { return ToVisibility(!string.IsNullOrEmpty(_message) && !_isErrorMessage); } }

        public Visibility ErrorMessageVisibility { get { return ToVisibility(!string.IsNullOrEmpty(_message) && _isErrorMessage); } }

        /// <summary>The Undo button of the message is shown only right after Reset to defaults.</summary>
        public Visibility UndoResetVisibility { get { return ToVisibility(_beforeReset != null); } }

        // ---------------------------------------------------------------- commands
        public RelayCommand OkCommand { get; }

        public RelayCommand ApplyCommand { get; }

        public RelayCommand ResetCommand { get; }

        public RelayCommand UndoResetCommand { get { return _undoResetCommand; } }

        public RelayCommand OpenSettingsFolderCommand { get; }

        public RelayCommand DismissMessageCommand { get; }

        // ---------------------------------------------------------------- actions
        private void Ok()
        {
            if (!ApplyNow(false)) return;
            EventHandler<bool> handler = CloseRequested;
            if (handler != null) handler(this, true);
        }

        private bool ApplyNow(bool confirm)
        {
            try
            {
                WizardConfig.Apply(_work);
                SaveWindowTheme();
                if (_onApplied != null) _onApplied();

                ForgetReset();
                if (confirm) ShowInfo("Settings applied.");
                return true;
            }
            catch (Exception ex)
            {
                ShowError("Could not apply the settings: " + ex.Message);
                return false;
            }
        }

        /// <summary>Resets the copy only; nothing is saved until Apply or OK, and Undo brings the previous values back.</summary>
        private void ResetToDefaults()
        {
            _beforeReset = _work;
            _work = new WizardSettings();
            BuildPages(CurrentPageIndex());
            ShowInfo("Every setting was reset to its default value. Nothing is saved until you press Apply or OK.");
            OnPropertyChanged(nameof(UndoResetVisibility));
            _undoResetCommand.RaiseCanExecuteChanged();
        }

        private void UndoReset()
        {
            if (_beforeReset == null) return;
            _work = _beforeReset;
            ForgetReset();
            BuildPages(CurrentPageIndex());
            ClearMessage();
        }

        private void OpenSettingsFolder()
        {
            try
            {
                Directory.CreateDirectory(WizardConfig.Folder);
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + WizardConfig.Folder + "\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ShowError("Could not open the settings folder: " + ex.Message);
            }
        }

        // ---------------------------------------------------------------- helpers
        private void BuildPages(int selectedIndex)
        {
            var builder = new SettingsPageBuilder(_work, _windowThemeRow, OpenSettingsFolderCommand);
            Pages = builder.BuildAll();
            SelectedPage = Pages[Math.Max(0, Math.Min(Pages.Count - 1, selectedIndex))];
        }

        private int CurrentPageIndex()
        {
            if (_pages == null || _selectedPage == null) return 0;
            for (int i = 0; i < _pages.Count; i++)
            {
                if (ReferenceEquals(_pages[i], _selectedPage)) return i;
            }
            return 0;
        }

        private void SaveWindowTheme()
        {
            ThemeMode mode;
            if (Enum.TryParse(_windowTheme, out mode) && mode != KemetTheme.LoadMode()) KemetTheme.SaveMode(mode);
        }

        private void ForgetReset()
        {
            if (_beforeReset == null) return;
            _beforeReset = null;
            OnPropertyChanged(nameof(UndoResetVisibility));
            _undoResetCommand.RaiseCanExecuteChanged();
        }

        private void ShowInfo(string text)
        {
            _isErrorMessage = false;
            Message = null;
            Message = text;
        }

        private void ShowError(string text)
        {
            _isErrorMessage = true;
            Message = null;
            Message = text;
        }

        private void ClearMessage()
        {
            Message = null;
        }

        private static Visibility ToVisibility(bool visible)
        {
            return visible ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
