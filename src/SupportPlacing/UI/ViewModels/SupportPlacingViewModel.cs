using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using Autodesk.Revit.DB;
using SupportPlacing.Models;
using KemetUI.Mvvm;
using SupportPlacing.Services;

namespace SupportPlacing.UI.ViewModels
{
    /// <summary>The state and rules of the main dialog. The window only binds to it.</summary>
    internal sealed class SupportPlacingViewModel : ViewModelBase
    {
        private readonly UserPreferencesService _preferencesService = new UserPreferencesService();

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

        public SupportPlacingViewModel(IList<FamilyItem> families, IList<LinkItem> links)
        {
            Families = families;
            Links = links;
            if (families.Count > 0) _selectedFamily = families[0];
            if (links.Count > 0) _selectedLink = links[0];

            CreateCommand = new RelayCommand(() => Accept(RunMode.Create));
            UpdateCommand = new RelayCommand(() => Accept(RunMode.Update));

            ApplyPreferences(_preferencesService.Load());
        }

        // ------------------------------------------------------------ result
        /// <summary>Raised when the dialog should close; true = a run was requested.</summary>
        public event Action<bool> CloseRequested;

        public SupportSettings Settings { get; private set; }
        public RunMode Mode { get; private set; }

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
                OnPropertyChanged(nameof(IsSlopeEnabled));
                OnPropertyChanged(nameof(IsDegreeEnabled));
                OnPropertyChanged(nameof(IsSisterDistanceEnabled));
                OnPropertyChanged(nameof(CanEditMinSlope));
                OnPropertyChanged(nameof(CanEditMaxSlope));
                OnPropertyChanged(nameof(CanEditMinDegree));
                OnPropertyChanged(nameof(CanEditMaxDegree));
            }
        }

        public bool IsSlopeEnabled { get { return Category != SupportCategory.CableTray; } }
        public bool IsDegreeEnabled { get { return Category == SupportCategory.CableTray; } }
        public bool IsSisterDistanceEnabled { get { return Category == SupportCategory.DoublePipe; } }

        // a filter field can be typed in when its check box is ticked AND the filter applies to the chosen category
        public bool CanEditMinSlope { get { return _useMinSlope && IsSlopeEnabled; } }
        public bool CanEditMaxSlope { get { return _useMaxSlope && IsSlopeEnabled; } }
        public bool CanEditMinDegree { get { return _useMinDegree && IsDegreeEnabled; } }
        public bool CanEditMaxDegree { get { return _useMaxDegree && IsDegreeEnabled; } }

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
            private set { SetProperty(ref _statusText, value); }
        }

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

        public bool UseMinSlope { get { return _useMinSlope; } set { if (SetProperty(ref _useMinSlope, value)) OnPropertyChanged(nameof(CanEditMinSlope)); } }
        public bool UseMaxSlope { get { return _useMaxSlope; } set { if (SetProperty(ref _useMaxSlope, value)) OnPropertyChanged(nameof(CanEditMaxSlope)); } }
        public string MinSlopeText { get { return _minSlopeText; } set { SetProperty(ref _minSlopeText, value); } }
        public string MaxSlopeText { get { return _maxSlopeText; } set { SetProperty(ref _maxSlopeText, value); } }

        public bool UseMinDegree { get { return _useMinDegree; } set { if (SetProperty(ref _useMinDegree, value)) OnPropertyChanged(nameof(CanEditMinDegree)); } }
        public bool UseMaxDegree { get { return _useMaxDegree; } set { if (SetProperty(ref _useMaxDegree, value)) OnPropertyChanged(nameof(CanEditMaxDegree)); } }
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

            SavePreferences();
            Settings = settings;
            Mode = mode;
            RaiseCloseRequested(true);
        }

        private void RaiseCloseRequested(bool accepted)
        {
            Action<bool> handler = CloseRequested;
            if (handler != null) handler(accepted);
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

            if (!TryParse(MaxLengthText, out value) || value < 0) { error = "'One support up to' must be a number of 0 or more."; return false; }
            result.MaxLength = MillimetersToFeet(value);
            if (result.MaxLength < result.MinLength) { error = "'One support up to' must not be smaller than 'Minimum length'."; return false; }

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
        private void ApplyPreferences(UserPreferences saved)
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

        private void SavePreferences()
        {
            UserPreferences preferences = new UserPreferences();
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
            _preferencesService.Save(preferences);
        }
    }
}
