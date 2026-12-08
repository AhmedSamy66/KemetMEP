using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using Autodesk.Revit.DB;
using KemetUI.Mvvm;
using SupportPlacing.Models;
using SupportPlacing.Services;
using Visibility = System.Windows.Visibility;
using KemetKit;

namespace SupportPlacing.UI.ViewModels
{
    /// <summary>The state and rules of the main (modeless) window. The window only binds to it.</summary>
    internal sealed class SupportPlacingViewModel : ViewModelBase
    {
        private readonly UserSettingsFile<SupportPlacingUserSettings> _userSettingsFile =
            new UserSettingsFile<SupportPlacingUserSettings>("SupportPlacing");
        private readonly Func<RunRequest, bool> _requestRun;
        private bool _isBusy;
        private string _resultTitle;
        private string _resultText;

        private FamilyItem _selectedFamily;
        private LinkItem _selectedLink;
        private bool _useLinkedFile;
        private int _categoryIndex;
        private bool _selectedOnly = true;
        private string _statusText = string.Empty;

        private string _distanceFromText = "300";
        private string _distanceBetweenText = "3000";
        private string _sisterDistanceText = "1219";
        private string _minLengthText = "300";
        private string _maxLengthText = "2000";

        private bool _useMinDimension;
        private bool _useMaxDimension;
        private string _minDimensionText = "300";
        private string _maxDimensionText = "600";

        private bool _useMinSlope;
        private bool _useMaxSlope = true;
        private string _minSlopeText = "0.0";
        private string _maxSlopeText = "100.0";

        private bool _useMinDegree;
        private bool _useMaxDegree = true;
        private string _minDegreeText = "0";
        private string _maxDegreeText = "45";

        /// <param name="requestRun">Queues a run for Revit (the ExternalEvent handler); false when Revit refused it.</param>
        public SupportPlacingViewModel(IList<FamilyItem> families, IList<LinkItem> links, Func<RunRequest, bool> requestRun)
        {
            _requestRun = requestRun;
            Families = families;
            Links = links;
            if (families.Count > 0) _selectedFamily = families[0];
            if (links.Count > 0) _selectedLink = links[0];

            CreateCommand = new RelayCommand(() => Accept(RunMode.Create));
            UpdateCommand = new RelayCommand(() => Accept(RunMode.Update));

            ApplyUserSettings(_userSettingsFile.Load());
        }

        // ------------------------------------------------------------ run state and result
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

        public ICommand CreateCommand { get; private set; }
        public ICommand UpdateCommand { get; private set; }

        // ------------------------------------------------------------ lists and choices
        public IList<FamilyItem> Families { get; private set; }
        public IList<LinkItem> Links { get; private set; }
        public bool HasLinks { get { return Links.Count > 0; } }

        public FamilyItem SelectedFamily
        {
            get { return _selectedFamily; }
            set { SetProperty(ref _selectedFamily, value); }
        }

        public LinkItem SelectedLink
        {
            get { return _selectedLink; }
            set { SetProperty(ref _selectedLink, value); }
        }

        public bool UseLinkedFile
        {
            get { return _useLinkedFile; }
            set { SetProperty(ref _useLinkedFile, value); }
        }

        public int CategoryIndex
        {
            get { return _categoryIndex; }
            set
            {
                if (!SetProperty(ref _categoryIndex, value)) return;
                OnPropertyChanged(nameof(SlopeVisibility));
                OnPropertyChanged(nameof(DegreeVisibility));
                OnPropertyChanged(nameof(SisterDistanceVisibility));
            }
        }

        // Only the groups that apply to the chosen category are shown (the old dialog showed them all, disabled).
        public Visibility SlopeVisibility { get { return ShowWhen(Category != SupportCategory.CableTray); } }
        public Visibility DegreeVisibility { get { return ShowWhen(Category == SupportCategory.CableTray); } }
        public Visibility SisterDistanceVisibility { get { return ShowWhen(Category == SupportCategory.DoublePipe); } }

        private static Visibility ShowWhen(bool isShown)
        {
            return isShown ? Visibility.Visible : Visibility.Collapsed;
        }

        private SupportCategory Category
        {
            get { return (SupportCategory)Math.Max(0, _categoryIndex); }
        }

        public bool SelectedOnly
        {
            get { return _selectedOnly; }
            set
            {
                if (!SetProperty(ref _selectedOnly, value)) return;
                OnPropertyChanged(nameof(AllElements));
            }
        }

        public bool AllElements
        {
            get { return !_selectedOnly; }
            set { SelectedOnly = !value; }
        }

        public string StatusText
        {
            get { return _statusText; }
            private set { if (SetProperty(ref _statusText, value)) OnPropertyChanged(nameof(StatusVisibility)); }
        }

        /// <summary>The error line under the buttons takes space only when there is an error.</summary>
        public Visibility StatusVisibility { get { return ShowWhen(!string.IsNullOrEmpty(_statusText)); } }

        // ------------------------------------------------------------ spacing (mm)
        public string DistanceFromText { get { return _distanceFromText; } set { SetProperty(ref _distanceFromText, value); } }
        public string DistanceBetweenText { get { return _distanceBetweenText; } set { SetProperty(ref _distanceBetweenText, value); } }
        public string SisterDistanceText { get { return _sisterDistanceText; } set { SetProperty(ref _sisterDistanceText, value); } }
        public string MinLengthText { get { return _minLengthText; } set { SetProperty(ref _minLengthText, value); } }
        public string MaxLengthText { get { return _maxLengthText; } set { SetProperty(ref _maxLengthText, value); } }

        // ------------------------------------------------------------ filters
        public bool UseMinDimension { get { return _useMinDimension; } set { SetProperty(ref _useMinDimension, value); } }
        public bool UseMaxDimension { get { return _useMaxDimension; } set { SetProperty(ref _useMaxDimension, value); } }
        public string MinDimensionText { get { return _minDimensionText; } set { SetProperty(ref _minDimensionText, value); } }
        public string MaxDimensionText { get { return _maxDimensionText; } set { SetProperty(ref _maxDimensionText, value); } }

        public bool UseMinSlope { get { return _useMinSlope; } set { SetProperty(ref _useMinSlope, value); } }
        public bool UseMaxSlope { get { return _useMaxSlope; } set { SetProperty(ref _useMaxSlope, value); } }
        public string MinSlopeText { get { return _minSlopeText; } set { SetProperty(ref _minSlopeText, value); } }
        public string MaxSlopeText { get { return _maxSlopeText; } set { SetProperty(ref _maxSlopeText, value); } }

        public bool UseMinDegree { get { return _useMinDegree; } set { SetProperty(ref _useMinDegree, value); } }
        public bool UseMaxDegree { get { return _useMaxDegree; } set { SetProperty(ref _useMaxDegree, value); } }
        public string MinDegreeText { get { return _minDegreeText; } set { SetProperty(ref _minDegreeText, value); } }
        public string MaxDegreeText { get { return _maxDegreeText; } set { SetProperty(ref _maxDegreeText, value); } }

        // ------------------------------------------------------------ accept + validation
        private void Accept(RunMode mode)
        {
            SupportSettings settings;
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

            RunRequest request = new RunRequest(mode, settings);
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
                ResultTitle = request.Mode == RunMode.Create ? "Create finished" : "Update finished";
                ResultText = report.ToText(request.Mode);
            }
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

        private bool TryBuildSettings(out SupportSettings settings, out string error)
        {
            settings = null;
            error = null;

            if (SelectedFamily == null)
            {
                error = "There is no Generic Model family type to use. Load the support family first.";
                return false;
            }

            SupportSettings result = new SupportSettings();
            result.SymbolId = SelectedFamily.Id;
            result.Category = Category;
            result.SelectedOnly = SelectedOnly;
            result.UseLinkedFile = UseLinkedFile;
            if (UseLinkedFile)
            {
                if (SelectedLink == null) { error = "Select the linked file."; return false; }
                result.LinkInstanceId = SelectedLink.Id;
            }

            double value;

            if (!TryParse(DistanceFromText, out value) || value < 0) { error = "'Distance from ends' must be a number of 0 or more."; return false; }
            result.DistanceFromEnds = MillimetersToFeet(value);

            if (!TryParse(DistanceBetweenText, out value) || value <= 0) { error = "'Max spacing' must be a number greater than 0."; return false; }
            result.MaxDistanceBetween = MillimetersToFeet(value);

            if (!TryParse(MinLengthText, out value) || value < 0) { error = "'Minimum length' must be a number of 0 or more."; return false; }
            result.MinLength = MillimetersToFeet(value);

            if (!TryParse(MaxLengthText, out value) || value < 0) { error = "'Maximum length' must be a number of 0 or more."; return false; }
            result.MaxLength = MillimetersToFeet(value);
            if (result.MaxLength < result.MinLength) { error = "'Maximum length' must not be smaller than 'Minimum length'."; return false; }

            if (Category == SupportCategory.DoublePipe)
            {
                if (!TryParse(SisterDistanceText, out value) || value <= 0) { error = "'Max gap between pipes' must be a number greater than 0."; return false; }
                result.MaxSisterDistance = MillimetersToFeet(value);
            }

            result.UseMinDimension = UseMinDimension;
            result.UseMaxDimension = UseMaxDimension;
            if (UseMinDimension)
            {
                if (!TryParse(MinDimensionText, out value) || value < 0) { error = "'Min dimension' must be a number of 0 or more."; return false; }
                result.MinDimension = MillimetersToFeet(value);
            }
            if (UseMaxDimension)
            {
                if (!TryParse(MaxDimensionText, out value) || value < 0) { error = "'Max dimension' must be a number of 0 or more."; return false; }
                result.MaxDimension = MillimetersToFeet(value);
            }
            if (UseMinDimension && UseMaxDimension && result.MinDimension > result.MaxDimension)
            {
                error = "'Min dimension' is bigger than 'Max dimension'.";
                return false;
            }

            if (Category == SupportCategory.CableTray) return TryBuildDegreeFilter(result, out settings, out error);
            return TryBuildSlopeFilter(result, out settings, out error);
        }

        private bool TryBuildDegreeFilter(SupportSettings result, out SupportSettings settings, out string error)
        {
            settings = null;
            error = null;
            double value;

            result.UseMinDegree = UseMinDegree;
            result.UseMaxDegree = UseMaxDegree;
            if (UseMinDegree)
            {
                if (!TryParse(MinDegreeText, out value)) { error = "'Min angle' is not a valid number."; return false; }
                result.MinDegree = value;
            }
            if (UseMaxDegree)
            {
                if (!TryParse(MaxDegreeText, out value)) { error = "'Max angle' is not a valid number."; return false; }
                result.MaxDegree = value;
            }
            if (UseMinDegree && UseMaxDegree && result.MinDegree > result.MaxDegree)
            {
                error = "'Min angle' is bigger than 'Max angle'.";
                return false;
            }

            settings = result;
            return true;
        }

        private bool TryBuildSlopeFilter(SupportSettings result, out SupportSettings settings, out string error)
        {
            settings = null;
            error = null;
            double value;

            result.UseMinSlope = UseMinSlope;
            result.UseMaxSlope = UseMaxSlope;
            if (UseMinSlope)
            {
                if (!TryParse(MinSlopeText, out value)) { error = "'Min slope' is not a valid number."; return false; }
                result.MinSlope = value / 100.0;     // typed as a percentage
            }
            if (UseMaxSlope)
            {
                if (!TryParse(MaxSlopeText, out value)) { error = "'Max slope' is not a valid number."; return false; }
                result.MaxSlope = value / 100.0;
            }
            if (UseMinSlope && UseMaxSlope && result.MinSlope > result.MaxSlope)
            {
                error = "'Min slope' is bigger than 'Max slope'.";
                return false;
            }

            settings = result;
            return true;
        }

        // ------------------------------------------------------------ preferences
        private void ApplyUserSettings(SupportPlacingUserSettings saved)
        {
            if (saved == null) return;

            FamilyItem family = Families.FirstOrDefault(item => item.Display == saved.Family);
            if (family != null) _selectedFamily = family;
            if (saved.CategoryIndex >= 0 && saved.CategoryIndex <= (int)SupportCategory.CableTray) _categoryIndex = saved.CategoryIndex;

            _distanceFromText = saved.DistanceFrom ?? _distanceFromText;
            _distanceBetweenText = saved.DistanceBetween ?? _distanceBetweenText;
            _sisterDistanceText = saved.SisterDistance ?? _sisterDistanceText;
            _minLengthText = saved.MinLength ?? _minLengthText;
            _maxLengthText = saved.MaxLength ?? _maxLengthText;

            _useMinDimension = saved.UseMinDimension;
            _useMaxDimension = saved.UseMaxDimension;
            _minDimensionText = saved.MinDimension ?? _minDimensionText;
            _maxDimensionText = saved.MaxDimension ?? _maxDimensionText;

            _useMinSlope = saved.UseMinSlope;
            _useMaxSlope = saved.UseMaxSlope;
            _minSlopeText = saved.MinSlope ?? _minSlopeText;
            _maxSlopeText = saved.MaxSlope ?? _maxSlopeText;

            _useMinDegree = saved.UseMinDegree;
            _useMaxDegree = saved.UseMaxDegree;
            _minDegreeText = saved.MinDegree ?? _minDegreeText;
            _maxDegreeText = saved.MaxDegree ?? _maxDegreeText;

            _selectedOnly = !saved.AllElements;
        }

        public void SaveUserSettings()
        {
            SupportPlacingUserSettings preferences = new SupportPlacingUserSettings();
            preferences.Family = SelectedFamily != null ? SelectedFamily.Display : null;
            preferences.CategoryIndex = CategoryIndex;
            preferences.DistanceFrom = DistanceFromText;
            preferences.DistanceBetween = DistanceBetweenText;
            preferences.SisterDistance = SisterDistanceText;
            preferences.MinLength = MinLengthText;
            preferences.MaxLength = MaxLengthText;
            preferences.UseMinDimension = UseMinDimension;
            preferences.UseMaxDimension = UseMaxDimension;
            preferences.MinDimension = MinDimensionText;
            preferences.MaxDimension = MaxDimensionText;
            preferences.UseMinSlope = UseMinSlope;
            preferences.UseMaxSlope = UseMaxSlope;
            preferences.MinSlope = MinSlopeText;
            preferences.MaxSlope = MaxSlopeText;
            preferences.UseMinDegree = UseMinDegree;
            preferences.UseMaxDegree = UseMaxDegree;
            preferences.MinDegree = MinDegreeText;
            preferences.MaxDegree = MaxDegreeText;
            preferences.AllElements = AllElements;
            _userSettingsFile.Save(preferences);
        }
    }
}
