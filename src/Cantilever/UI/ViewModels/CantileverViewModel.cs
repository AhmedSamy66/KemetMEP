using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using Autodesk.Revit.DB;
using Cantilever.Helpers;
using Cantilever.Models;
using KemetKit;
using KemetUI.Mvvm;
using Visibility = System.Windows.Visibility;

namespace Cantilever.UI.ViewModels
{
    /// <summary>The state and rules of the main (modeless) window. The window only binds to it.</summary>
    internal sealed class CantileverViewModel : ViewModelBase
    {
        private readonly UserSettingsFile<CantileverUserSettings> _userSettingsFile =
            new UserSettingsFile<CantileverUserSettings>("Cantilever");
        private readonly Func<RunRequest, bool> _requestRun;

        private bool _isBusy;
        private string _statusText = string.Empty;
        private string _resultTitle;
        private string _resultText;

        private BuiltInFamily _selectedFamily;

        // Defaults of the old dialog (mm).
        private string _distanceFromText = "300";
        private string _maxSpacingText = "1200";
        private string _minLengthText = "200";
        private string _maxLengthText = "1400";
        private string _maxArmLengthText = CantileverConstants.DefaultMaxArmLength;

        /// <param name="requestRun">Queues a run for Revit (the ExternalEvent handler); false when Revit refused it.</param>
        public CantileverViewModel(Func<RunRequest, bool> requestRun)
        {
            _requestRun = requestRun;
            // Only the families that ship with the add-in: a family of the project can not be chosen (it may not fit the add-in).
            Families = CantileverFamilies.CreateList();
            _selectedFamily = Families.FirstOrDefault();

            PlaceCommand = new RelayCommand(Place);

            ApplyUserSettings(_userSettingsFile.Load());
        }

        // ------------------------------------------------------------ busy state and result
        /// <summary>A run is queued or working: the window is disabled and can not be closed.</summary>
        public bool IsBusy
        {
            get { return _isBusy; }
            private set { if (SetProperty(ref _isBusy, value)) OnPropertyChanged(nameof(IsIdle)); }
        }

        public bool IsIdle { get { return !_isBusy; } }

        /// <summary>Counts of the last run, shown in the window (it stays open, so there is no report dialog).</summary>
        public string ResultTitle { get { return _resultTitle; } private set { SetProperty(ref _resultTitle, value); } }

        public string ResultText
        {
            get { return _resultText; }
            private set { if (SetProperty(ref _resultText, value)) OnPropertyChanged(nameof(ResultVisibility)); }
        }

        public Visibility ResultVisibility { get { return ShowWhen(!string.IsNullOrEmpty(_resultText)); } }

        public string StatusText
        {
            get { return _statusText; }
            private set { if (SetProperty(ref _statusText, value)) OnPropertyChanged(nameof(StatusVisibility)); }
        }

        /// <summary>The error line under the buttons takes space only when there is an error.</summary>
        public Visibility StatusVisibility { get { return ShowWhen(!string.IsNullOrEmpty(_statusText)); } }

        public ICommand PlaceCommand { get; private set; }

        // ------------------------------------------------------------ family
        public IList<BuiltInFamily> Families { get; private set; }

        public BuiltInFamily SelectedFamily
        {
            get { return _selectedFamily; }
            set { SetProperty(ref _selectedFamily, value); }
        }

        // ------------------------------------------------------------ spacing and range (mm)
        public string DistanceFromText { get { return _distanceFromText; } set { SetProperty(ref _distanceFromText, value); } }
        public string MaxSpacingText { get { return _maxSpacingText; } set { SetProperty(ref _maxSpacingText, value); } }
        public string MinLengthText { get { return _minLengthText; } set { SetProperty(ref _minLengthText, value); } }
        public string MaxLengthText { get { return _maxLengthText; } set { SetProperty(ref _maxLengthText, value); } }
        public string MaxArmLengthText { get { return _maxArmLengthText; } set { SetProperty(ref _maxArmLengthText, value); } }

        private static Visibility ShowWhen(bool isShown)
        {
            return isShown ? Visibility.Visible : Visibility.Collapsed;
        }

        // ------------------------------------------------------------ run
        private void Place()
        {
            CantileverSettings settings;
            string error;
            if (!TryBuildSettings(out settings, out error))
            {
                StatusText = error;
                return;
            }

            SaveUserSettings();
            StatusText = null;
            ResultText = null;
            IsBusy = true;

            RunRequest request = new RunRequest(settings);
            if (_requestRun == null || !_requestRun(request))
            {
                IsBusy = false;
                StatusText = "Revit is busy. Finish the current command (Esc) and try again.";
            }
        }

        /// <summary>Called by the run handler (on Revit's thread, which is also the window's) when a run is over.</summary>
        public void ShowRunResult(RunRequest request, RunReport report, string error)
        {
            IsBusy = false;
            StatusText = error;
            if (report != null)
            {
                ResultTitle = "Place supports finished";
                ResultText = report.ToText();
            }
        }

        private bool TryBuildSettings(out CantileverSettings settings, out string error)
        {
            settings = null;
            error = null;

            if (SelectedFamily == null)
            {
                error = "Choose the support family.";
                return false;
            }

            CantileverSettings result = new CantileverSettings();
            result.FamilyName = SelectedFamily.Name;
            double value;

            if (!TryParse(DistanceFromText, out value) || value < 0) { error = "'Distance from ends' must be a number of 0 or more."; return false; }
            result.DistanceFromEnds = MillimetersToFeet(value);

            if (!TryParse(MaxSpacingText, out value) || value <= 0) { error = "'Max spacing' must be a number greater than 0."; return false; }
            result.MaxSpacing = MillimetersToFeet(value);

            if (!TryParse(MinLengthText, out value) || value < 0) { error = "'Minimum length' must be a number of 0 or more."; return false; }
            result.MinLength = MillimetersToFeet(value);

            if (!TryParse(MaxLengthText, out value) || value < 0) { error = "'Maximum length' must be a number of 0 or more."; return false; }
            result.MaxLength = MillimetersToFeet(value);
            if (result.MaxLength < result.MinLength) { error = "'Maximum length' must not be smaller than 'Minimum length'."; return false; }

            if (!TryParse(MaxArmLengthText, out value) || value < CantileverConstants.MinArmLengthMillimeters)
            {
                error = "'Max arm length' must be a number of " + CantileverConstants.MinArmLengthMillimeters + " or more.";
                return false;
            }
            result.MaxArmLength = MillimetersToFeet(value);

            settings = result;
            return true;
        }

        private static bool TryParse(string text, out double value)
        {
            value = 0.0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string normalized = text.Trim().Replace(',', '.');
            return double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private static double MillimetersToFeet(double millimeters)
        {
            return UnitUtils.ConvertToInternalUnits(millimeters, UnitTypeId.Millimeters);
        }

        // ------------------------------------------------------------ preferences
        private void ApplyUserSettings(CantileverUserSettings saved)
        {
            if (saved == null) return;

            BuiltInFamily family = Families.FirstOrDefault(item => item.Name == saved.Family);
            if (family != null) _selectedFamily = family;

            _distanceFromText = saved.DistanceFrom ?? _distanceFromText;
            _maxSpacingText = saved.MaxSpacing ?? _maxSpacingText;
            _minLengthText = saved.MinLength ?? _minLengthText;
            _maxLengthText = saved.MaxLength ?? _maxLengthText;
            _maxArmLengthText = saved.MaxArmLength ?? _maxArmLengthText;
        }

        public void SaveUserSettings()
        {
            CantileverUserSettings preferences = new CantileverUserSettings();
            preferences.Family = SelectedFamily != null ? SelectedFamily.Name : null;
            preferences.DistanceFrom = DistanceFromText;
            preferences.MaxSpacing = MaxSpacingText;
            preferences.MinLength = MinLengthText;
            preferences.MaxLength = MaxLengthText;
            preferences.MaxArmLength = MaxArmLengthText;
            _userSettingsFile.Save(preferences);
        }
    }
}
