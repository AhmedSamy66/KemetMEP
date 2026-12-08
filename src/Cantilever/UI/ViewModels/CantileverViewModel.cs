using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using Autodesk.Revit.DB;
using Cantilever.Models;
using KemetKit;
using KemetUI.Mvvm;
using Visibility = System.Windows.Visibility;

namespace Cantilever.UI.ViewModels
{
    /// <summary>The state and rules of the main (modeless) window. The window only binds to it.</summary>
    internal sealed class CantileverViewModel : ViewModelBase
    {
        private const string NotPickedText = "Not picked yet";
        private const string PreferredFamilyWord = "cantilever";

        private readonly UserSettingsFile<CantileverUserSettings> _userSettingsFile =
            new UserSettingsFile<CantileverUserSettings>("Cantilever");
        private readonly Func<RunRequest, bool> _requestRun;
        private readonly Func<PickKind, bool> _requestPick;

        private bool _isBusy;
        private bool _isWindowHidden;
        private string _statusText = string.Empty;
        private string _resultTitle;
        private string _resultText;

        private FamilyItem _selectedFamily;
        private bool _pickedWallAndElement;
        private WallTarget _pickedWall;
        private ElementId _pickedElementId;
        private string _wallText = NotPickedText;
        private string _elementText = NotPickedText;

        // Defaults of the old dialog (mm).
        private string _distanceFromText = "300";
        private string _maxSpacingText = "1200";
        private string _minLengthText = "200";
        private string _maxLengthText = "1400";

        /// <param name="requestRun">Queues a run for Revit (the ExternalEvent handler); false when Revit refused it.</param>
        /// <param name="requestPick">Queues a pick in the model; false when Revit refused it.</param>
        public CantileverViewModel(IList<FamilyItem> families, Func<RunRequest, bool> requestRun, Func<PickKind, bool> requestPick)
        {
            _requestRun = requestRun;
            _requestPick = requestPick;
            Families = families;
            _selectedFamily = families.FirstOrDefault(item => item.Display.IndexOf(PreferredFamilyWord, StringComparison.OrdinalIgnoreCase) >= 0)
                ?? families.FirstOrDefault();

            PlaceCommand = new RelayCommand(Place);
            PickWallCommand = new RelayCommand(() => StartPick(PickKind.Wall, "Pick the wall in the Revit view..."));
            PickElementCommand = new RelayCommand(() => StartPick(PickKind.MepElement, "Pick the element in the Revit view..."));

            ApplyUserSettings(_userSettingsFile.Load());
        }

        /// <summary>The window must hide itself: the user is about to pick in the Revit view.</summary>
        public event EventHandler PickingStarted;

        /// <summary>The window can show itself again.</summary>
        public event EventHandler PickingFinished;

        // ------------------------------------------------------------ busy state and result
        /// <summary>A run or a pick is queued or working: the window is disabled and can not be closed.</summary>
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
        public ICommand PickWallCommand { get; private set; }
        public ICommand PickElementCommand { get; private set; }

        // ------------------------------------------------------------ family
        public IList<FamilyItem> Families { get; private set; }

        public FamilyItem SelectedFamily
        {
            get { return _selectedFamily; }
            set { SetProperty(ref _selectedFamily, value); }
        }

        // ------------------------------------------------------------ spacing and range (mm)
        public string DistanceFromText { get { return _distanceFromText; } set { SetProperty(ref _distanceFromText, value); } }
        public string MaxSpacingText { get { return _maxSpacingText; } set { SetProperty(ref _maxSpacingText, value); } }
        public string MinLengthText { get { return _minLengthText; } set { SetProperty(ref _minLengthText, value); } }
        public string MaxLengthText { get { return _maxLengthText; } set { SetProperty(ref _maxLengthText, value); } }

        // ------------------------------------------------------------ mode (next to the Place button)
        public bool PickedWallAndElement
        {
            get { return _pickedWallAndElement; }
            set
            {
                if (!SetProperty(ref _pickedWallAndElement, value)) return;
                OnPropertyChanged(nameof(SelectedElements));
                OnPropertyChanged(nameof(PickedCardVisibility));
                StatusText = null;
            }
        }

        public bool SelectedElements
        {
            get { return !_pickedWallAndElement; }
            set { PickedWallAndElement = !value; }
        }

        /// <summary>The wall / element card only applies to the "picked wall and element" mode.</summary>
        public Visibility PickedCardVisibility { get { return ShowWhen(_pickedWallAndElement); } }

        public string WallText { get { return _wallText; } private set { SetProperty(ref _wallText, value); } }
        public string ElementText { get { return _elementText; } private set { SetProperty(ref _elementText, value); } }

        private RunMode Mode
        {
            get { return _pickedWallAndElement ? RunMode.PickedWallAndElement : RunMode.SelectedElements; }
        }

        private static Visibility ShowWhen(bool isShown)
        {
            return isShown ? Visibility.Visible : Visibility.Collapsed;
        }

        // ------------------------------------------------------------ pick
        private void StartPick(PickKind kind, string statusText)
        {
            StatusText = null;
            IsBusy = true;
            _isWindowHidden = true;
            RaiseEvent(PickingStarted);

            if (_requestPick == null || !_requestPick(kind))
            {
                ShowPickResult(new PickResult { Kind = kind, Error = "Revit is busy. Finish the current command (Esc) and try again." });
            }
        }

        /// <summary>Called by the pick handler (on Revit's thread, which is also the window's) when a pick is over.</summary>
        public void ShowPickResult(PickResult result)
        {
            IsBusy = false;
            if (_isWindowHidden)
            {
                _isWindowHidden = false;
                RaiseEvent(PickingFinished);
            }

            if (result.Error != null)
            {
                StatusText = result.Error;
                return;
            }
            if (result.IsCancelled) return;   // Esc: the previous pick stays

            if (result.Kind == PickKind.Wall)
            {
                _pickedWall = result.Wall;
                WallText = result.Display;
            }
            else
            {
                _pickedElementId = result.ElementId;
                ElementText = result.Display;
            }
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

            RunRequest request = new RunRequest(Mode, settings, _pickedWall, _pickedElementId);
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
                ResultText = report.ToText(request.Mode);
            }
        }

        private bool TryBuildSettings(out CantileverSettings settings, out string error)
        {
            settings = null;
            error = null;

            if (SelectedFamily == null)
            {
                error = "There is no Generic Model family type to use. Load the cantilever family first.";
                return false;
            }
            if (_pickedWallAndElement && _pickedWall == null) { error = "Pick the wall first."; return false; }
            if (_pickedWallAndElement && _pickedElementId == null) { error = "Pick the element first."; return false; }

            CantileverSettings result = new CantileverSettings();
            result.SymbolId = SelectedFamily.Id;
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

        private void RaiseEvent(EventHandler handler)
        {
            if (handler != null) handler(this, EventArgs.Empty);
        }

        // ------------------------------------------------------------ preferences
        private void ApplyUserSettings(CantileverUserSettings saved)
        {
            if (saved == null) return;

            FamilyItem family = Families.FirstOrDefault(item => item.Display == saved.Family);
            if (family != null) _selectedFamily = family;

            _distanceFromText = saved.DistanceFrom ?? _distanceFromText;
            _maxSpacingText = saved.MaxSpacing ?? _maxSpacingText;
            _minLengthText = saved.MinLength ?? _minLengthText;
            _maxLengthText = saved.MaxLength ?? _maxLengthText;
            _pickedWallAndElement = saved.PickedWallAndElement;
        }

        public void SaveUserSettings()
        {
            CantileverUserSettings preferences = new CantileverUserSettings();
            preferences.Family = SelectedFamily != null ? SelectedFamily.Display : null;
            preferences.DistanceFrom = DistanceFromText;
            preferences.MaxSpacing = MaxSpacingText;
            preferences.MinLength = MinLengthText;
            preferences.MaxLength = MaxLengthText;
            preferences.PickedWallAndElement = PickedWallAndElement;
            _userSettingsFile.Save(preferences);
        }
    }
}
