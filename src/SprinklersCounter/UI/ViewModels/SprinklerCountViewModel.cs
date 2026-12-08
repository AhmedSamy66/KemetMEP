using System;
using System.Collections.Generic;
using System.Windows;
using KemetUI.Mvvm;
using SprinklersCounter.Models;

namespace SprinklersCounter.UI.ViewModels
{
    /// <summary>
    /// State and commands of the Sprinkler count window. No Revit API calls here: the window is modeless, so the two actions that need the
    /// Revit API are handed in as callbacks (the workflow posts them to Revit); closing is done by the window itself.
    /// </summary>
    internal sealed class SprinklerCountViewModel : ViewModelBase
    {
        private readonly SprinklerCountResult _result;
        private string _errorText = string.Empty;

        public SprinklerCountViewModel(SprinklerCountResult result, Action selectSprinklers, Action countAnother)
        {
            if (result == null) throw new ArgumentNullException("result");
            if (selectSprinklers == null) throw new ArgumentNullException("selectSprinklers");
            if (countAnother == null) throw new ArgumentNullException("countAnother");
            _result = result;

            SelectSprinklersCommand = new RelayCommand(selectSprinklers, () => _result.TotalCount > 0);
            CountAnotherCommand = new RelayCommand(countAnother);
            CloseCommand = new RelayCommand(RequestClose);
        }

        /// <summary>Raised when the close command runs; the window closes itself (code-behind).</summary>
        public event EventHandler CloseRequested;

        public RelayCommand SelectSprinklersCommand { get; private set; }

        public RelayCommand CountAnotherCommand { get; private set; }

        public RelayCommand CloseCommand { get; private set; }

        public int TotalCount
        {
            get { return _result.TotalCount; }
        }

        public string CountCaption
        {
            get { return _result.TotalCount == 1 ? "sprinkler" : "sprinklers"; }
        }

        public string PipeDescription
        {
            get { return _result.PipeDescription; }
        }

        public IList<SprinklerTypeCount> CountByType
        {
            get { return _result.CountByType; }
        }

        public string StatusText
        {
            get { return string.Format("Pipes, fittings and accessories walked through: {0}", _result.NetworkElementCount); }
        }

        public Visibility TypeTableVisibility
        {
            get { return _result.TotalCount > 0 ? Visibility.Visible : Visibility.Collapsed; }
        }

        public Visibility NoSprinklersNoticeVisibility
        {
            get { return _result.TotalCount == 0 ? Visibility.Visible : Visibility.Collapsed; }
        }

        /// <summary>Last message of an action that could not be done (e.g. the sprinklers are in another project).</summary>
        public string ErrorText
        {
            get { return _errorText; }
            private set { if (SetProperty(ref _errorText, value)) OnPropertyChanged(nameof(ErrorVisibility)); }
        }

        public Visibility ErrorVisibility
        {
            get { return string.IsNullOrEmpty(_errorText) ? Visibility.Collapsed : Visibility.Visible; }
        }

        public void ShowError(string message)
        {
            ErrorText = message ?? string.Empty;
        }

        private void RequestClose()
        {
            EventHandler handler = CloseRequested;
            if (handler != null) handler(this, EventArgs.Empty);
        }
    }
}
