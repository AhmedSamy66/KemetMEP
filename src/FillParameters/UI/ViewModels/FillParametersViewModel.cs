using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using FillParameters.Models;
using FillParameters.Services;
using KemetUI.Mvvm;
using KemetKit;

namespace FillParameters.UI.ViewModels
{
    /// <summary>
    /// State and commands of the Fill Parameters window (tabs: Rooms, GUID, CSV).
    /// It never calls the Revit API and knows no Revit UI type: a button builds a <see cref="FillRequest"/> and hands it to
    /// <c>requestFill</c> (the command connects it to the ExternalEvent handler), which reports back through <see cref="ShowFillResult"/>.
    /// </summary>
    internal sealed class FillParametersViewModel : ViewModelBase
    {
        private const string StatusReady = "Ready.";

        private static readonly string[] IdColumnCandidates = { "elementid", "elementsid", "id", "revitid", "elemid", "uniqueid", "guid" };

        private readonly Func<FillRequest, bool> _requestFill;
        private readonly Func<bool> _requestLinkNames;
        private readonly UserSettingsFile<FillParametersUserSettings> _userSettingsFile =
            new UserSettingsFile<FillParametersUserSettings>("FillParameters");
        private readonly List<RelayCommand> _commands = new List<RelayCommand>();
        private readonly Dictionary<string, bool> _columnSelection = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        private string _selectedLinkName;
        private string _roomNameParameter;
        private string _roomNumberParameter;
        private string _guidParameter;
        private string _csvFilePath;
        private string _idColumn;
        private string _csvInfoText = "No CSV file selected.";
        private string _statusText = StatusReady;
        private string _reportText = string.Empty;
        private bool _skipEmptyValues;
        private bool _isBusy;
        private bool _isWindowHidden;
        private int _selectedTabIndex;

        /// <param name="requestFill">Queues a fill for Revit; false when Revit refused it. The result comes back through <see cref="ShowFillResult"/>.</param>
        /// <param name="requestLinkNames">Queues a re-read of the loaded links; the names come back through <see cref="ShowLinkNames"/>.</param>
        public FillParametersViewModel(Func<FillRequest, bool> requestFill, Func<bool> requestLinkNames,
            IList<string> linkNames)
        {
            _requestFill = requestFill;
            _requestLinkNames = requestLinkNames;

            LinkNames = new ObservableCollection<string>();
            CsvColumnNames = new ObservableCollection<string>();
            ParameterColumns = new ObservableCollection<CsvColumnViewModel>();

            FillRoomsAutomaticCommand = Register(new RelayCommand(() => StartRooms(FillOperation.RoomsAutomatic), CanFillRoomsAutomatic));
            FillRoomsBySelectionCommand = Register(new RelayCommand(() => StartRooms(FillOperation.RoomsBySelection), CanFillRoomsBySelection));
            RefreshLinksCommand = Register(new RelayCommand(RefreshLinks, () => IsIdle));
            FillGuidCommand = Register(new RelayCommand(StartGuid, CanFillGuid));
            ReloadCsvCommand = Register(new RelayCommand(LoadCsvHeaders, () => IsIdle && !string.IsNullOrWhiteSpace(_csvFilePath)));
            SelectAllColumnsCommand = Register(new RelayCommand(() => SetAllColumns(true), () => IsIdle && ParameterColumns.Count > 0));
            ClearColumnsCommand = Register(new RelayCommand(() => SetAllColumns(false), () => IsIdle && ParameterColumns.Count > 0));
            FillCsvCurrentSelectionCommand = Register(new RelayCommand(() => StartCsv(FillOperation.CsvCurrentSelection), CanFillCsv));
            FillCsvPickedElementsCommand = Register(new RelayCommand(() => StartCsv(FillOperation.CsvPickedElements), CanFillCsv));

            FillParametersUserSettings settings = _userSettingsFile.Load() ?? new FillParametersUserSettings();
            _roomNameParameter = settings.RoomNameParameter;
            _roomNumberParameter = settings.RoomNumberParameter;
            _guidParameter = settings.GuidParameter;
            _skipEmptyValues = settings.SkipEmptyValues;
            _selectedTabIndex = settings.SelectedTabIndex >= 0 && settings.SelectedTabIndex <= 2 ? settings.SelectedTabIndex : 0;   // Rooms, GUID, CSV
            _idColumn = settings.CsvIdColumn;

            ApplyLinkNames(linkNames, settings.LinkName);

            _csvFilePath = settings.CsvFilePath;
            if (!string.IsNullOrWhiteSpace(_csvFilePath) && File.Exists(_csvFilePath))
            {
                LoadCsvHeaders();
            }
        }

        /// <summary>The window must hide itself: the user is about to pick in the Revit view.</summary>
        public event EventHandler PickingStarted;

        /// <summary>The window can show itself again.</summary>
        public event EventHandler PickingFinished;

        public ObservableCollection<string> LinkNames { get; }

        public ObservableCollection<string> CsvColumnNames { get; }

        public ObservableCollection<CsvColumnViewModel> ParameterColumns { get; }

        public RelayCommand FillRoomsAutomaticCommand { get; }

        public RelayCommand FillRoomsBySelectionCommand { get; }

        public RelayCommand RefreshLinksCommand { get; }

        public RelayCommand FillGuidCommand { get; }

        public RelayCommand ReloadCsvCommand { get; }

        public RelayCommand SelectAllColumnsCommand { get; }

        public RelayCommand ClearColumnsCommand { get; }

        public RelayCommand FillCsvCurrentSelectionCommand { get; }

        public RelayCommand FillCsvPickedElementsCommand { get; }

        public bool IsBusy
        {
            get { return _isBusy; }
            private set
            {
                if (SetProperty(ref _isBusy, value))
                {
                    OnPropertyChanged(nameof(IsIdle));
                    RefreshCommands();
                }
            }
        }

        public bool IsIdle
        {
            get { return !_isBusy; }
        }

        public int SelectedTabIndex
        {
            get { return _selectedTabIndex; }
            set { SetProperty(ref _selectedTabIndex, value); }
        }

        public string SelectedLinkName
        {
            get { return _selectedLinkName; }
            set { SetAndRefresh(ref _selectedLinkName, value); }
        }

        public string RoomNameParameter
        {
            get { return _roomNameParameter; }
            set { SetAndRefresh(ref _roomNameParameter, value); }
        }

        public string RoomNumberParameter
        {
            get { return _roomNumberParameter; }
            set { SetAndRefresh(ref _roomNumberParameter, value); }
        }

        public string GuidParameter
        {
            get { return _guidParameter; }
            set { SetAndRefresh(ref _guidParameter, value); }
        }

        public string CsvFilePath
        {
            get { return _csvFilePath; }
            set { SetAndRefresh(ref _csvFilePath, value); }
        }

        public string CsvInfoText
        {
            get { return _csvInfoText; }
            private set { SetProperty(ref _csvInfoText, value); }
        }

        public string IdColumn
        {
            get { return _idColumn; }
            set
            {
                if (SetAndRefresh(ref _idColumn, value))
                {
                    RebuildParameterColumns();
                }
            }
        }

        public bool SkipEmptyValues
        {
            get { return _skipEmptyValues; }
            set { SetProperty(ref _skipEmptyValues, value); }
        }

        public string StatusText
        {
            get { return _statusText; }
            private set { SetProperty(ref _statusText, value); }
        }

        public string ReportText
        {
            get { return _reportText; }
            private set { if (SetProperty(ref _reportText, value)) OnPropertyChanged(nameof(ReportVisibility)); }
        }

        /// <summary>The result strip takes space only after a run.</summary>
        public System.Windows.Visibility ReportVisibility
        {
            get { return string.IsNullOrEmpty(_reportText) ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible; }
        }

        /// <summary>Called by the window after the user picked a CSV file in the file dialog.</summary>
        public void LoadCsvFile(string filePath)
        {
            CsvFilePath = filePath;
            LoadCsvHeaders();
        }

        public void SaveUserSettings()
        {
            _userSettingsFile.Save(new FillParametersUserSettings
            {
                LinkName = _selectedLinkName ?? string.Empty,
                RoomNameParameter = (_roomNameParameter ?? string.Empty).Trim(),
                RoomNumberParameter = (_roomNumberParameter ?? string.Empty).Trim(),
                GuidParameter = (_guidParameter ?? string.Empty).Trim(),
                CsvFilePath = (_csvFilePath ?? string.Empty).Trim(),
                CsvIdColumn = _idColumn ?? string.Empty,
                SkipEmptyValues = _skipEmptyValues,
                SelectedTabIndex = _selectedTabIndex
            });
        }

        // ------------------------------------------------------------------ rooms

        private bool CanFillRoomsAutomatic()
        {
            return IsIdle && !string.IsNullOrWhiteSpace(_selectedLinkName) && HasRoomParameterNames();
        }

        private bool CanFillRoomsBySelection()
        {
            return IsIdle && HasRoomParameterNames();
        }

        private bool HasRoomParameterNames()
        {
            return !string.IsNullOrWhiteSpace(_roomNameParameter) && !string.IsNullOrWhiteSpace(_roomNumberParameter);
        }

        private void StartRooms(FillOperation operation)
        {
            var request = new FillRequest
            {
                Operation = operation,
                Rooms = new RoomFillOptions
                {
                    LinkName = _selectedLinkName,
                    RoomNameParameter = _roomNameParameter.Trim(),
                    RoomNumberParameter = _roomNumberParameter.Trim()
                }
            };

            string status = operation == FillOperation.RoomsAutomatic
                ? "Select the elements in the Revit view..."
                : "Select elements, then click a room in the link. Press Esc to finish...";
            StartOperation(request, true, status);
        }

        private void RefreshLinks()
        {
            IsBusy = true;
            StatusText = "Refreshing the link list...";
            if (_requestLinkNames == null || !_requestLinkNames())
            {
                IsBusy = false;
                StatusText = "Revit is busy right now. Try again in a moment.";
            }
        }

        /// <summary>Called by the link list handler (on Revit's thread, which is also the window's).</summary>
        public void ShowLinkNames(IList<string> linkNames)
        {
            ApplyLinkNames(linkNames, _selectedLinkName);
            StatusText = linkNames.Count == 0 ? "No loaded Revit links were found." : StatusReady;
            IsBusy = false;
        }

        private void ApplyLinkNames(IList<string> linkNames, string preferredName)
        {
            LinkNames.Clear();
            foreach (string name in linkNames)
            {
                LinkNames.Add(name);
            }

            string selected = LinkNames.FirstOrDefault(name => string.Equals(name, preferredName, StringComparison.Ordinal));
            if (selected == null && LinkNames.Count == 1)
            {
                selected = LinkNames[0];
            }

            SelectedLinkName = selected;
        }

        // ------------------------------------------------------------------ GUID

        private bool CanFillGuid()
        {
            return IsIdle && !string.IsNullOrWhiteSpace(_guidParameter);
        }

        private void StartGuid()
        {
            var request = new FillRequest
            {
                Operation = FillOperation.Guid,
                Guid = new GuidFillOptions { ParameterName = _guidParameter.Trim() }
            };

            StartOperation(request, true, "Select the elements in the Revit view...");
        }

        // ------------------------------------------------------------------ CSV

        private bool CanFillCsv()
        {
            return IsIdle
                && !string.IsNullOrWhiteSpace(_csvFilePath)
                && !string.IsNullOrWhiteSpace(_idColumn)
                && ParameterColumns.Any(column => column.IsSelected);
        }

        private void StartCsv(FillOperation operation)
        {
            var request = new FillRequest
            {
                Operation = operation,
                Csv = new CsvFillOptions
                {
                    FilePath = _csvFilePath.Trim(),
                    IdColumn = _idColumn,
                    ParameterColumns = ParameterColumns.Where(column => column.IsSelected).Select(column => column.Name).ToList(),
                    SkipEmptyValues = _skipEmptyValues
                }
            };

            bool needsPicking = operation == FillOperation.CsvPickedElements;
            StartOperation(request, needsPicking, needsPicking ? "Select the elements in the Revit view..." : "Filling the selected elements...");
        }

        /// <summary>Reads the header row of the CSV file and rebuilds the id-column list and the parameter-column list.</summary>
        private void LoadCsvHeaders()
        {
            string previousIdColumn = _idColumn;

            CsvColumnNames.Clear();
            ParameterColumns.Clear();

            try
            {
                CsvTable table = CsvTableReader.ReadFile((_csvFilePath ?? string.Empty).Trim());

                foreach (string header in table.Headers)
                {
                    bool isNew = header.Length > 0 && !CsvColumnNames.Any(name => string.Equals(name, header, StringComparison.OrdinalIgnoreCase));
                    if (isNew)
                    {
                        CsvColumnNames.Add(header);
                    }
                }

                string idColumn = CsvColumnNames.FirstOrDefault(name => string.Equals(name, previousIdColumn, StringComparison.OrdinalIgnoreCase))
                    ?? DetectIdColumn(CsvColumnNames);

                SetProperty(ref _idColumn, idColumn, nameof(IdColumn));
                RebuildParameterColumns();
                CsvInfoText = string.Format("{0} row(s), {1} column(s).", table.Rows.Count, CsvColumnNames.Count);
            }
            catch (UserFacingException ex)
            {
                SetProperty(ref _idColumn, null, nameof(IdColumn));
                CsvInfoText = ex.Message;
            }

            RefreshCommands();
        }

        private void RebuildParameterColumns()
        {
            foreach (CsvColumnViewModel column in ParameterColumns)
            {
                _columnSelection[column.Name] = column.IsSelected;
            }

            ParameterColumns.Clear();
            foreach (string name in CsvColumnNames)
            {
                if (string.Equals(name, _idColumn, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                bool isSelected;
                if (!_columnSelection.TryGetValue(name, out isSelected))
                {
                    isSelected = true;
                }

                ParameterColumns.Add(new CsvColumnViewModel(name, isSelected, RefreshCommands));
            }

            RefreshCommands();
        }

        private void SetAllColumns(bool isSelected)
        {
            foreach (CsvColumnViewModel column in ParameterColumns)
            {
                column.IsSelected = isSelected;
            }
        }

        /// <summary>Picks the column whose header looks like "Element ID" / "ElementId" / "Id" ...</summary>
        private static string DetectIdColumn(IEnumerable<string> headers)
        {
            List<KeyValuePair<string, string>> normalized = headers
                .Select(header => new KeyValuePair<string, string>(header, Normalize(header)))
                .ToList();

            foreach (string candidate in IdColumnCandidates)
            {
                foreach (KeyValuePair<string, string> pair in normalized)
                {
                    if (pair.Value == candidate)
                    {
                        return pair.Key;
                    }
                }
            }

            return null;
        }

        private static string Normalize(string header)
        {
            return header.ToLowerInvariant().Replace(" ", string.Empty).Replace("_", string.Empty).Replace("-", string.Empty).Replace(".", string.Empty);
        }

        // ------------------------------------------------------------------ running an operation

        private void StartOperation(FillRequest request, bool needsPicking, string statusText)
        {
            SaveUserSettings();

            ReportText = string.Empty;
            StatusText = statusText;
            IsBusy = true;

            if (needsPicking)
            {
                _isWindowHidden = true;
                RaiseEvent(PickingStarted);
            }

            if (_requestFill == null || !_requestFill(request))
            {
                FinishOperation("Revit is busy right now. Try again in a moment.", null);
            }
        }

        /// <summary>Called by the fill handler (on Revit's thread, which is also the window's) when a fill is over.</summary>
        public void ShowFillResult(FillReport report)
        {
            string status;
            if (!string.IsNullOrEmpty(report.FatalError))
            {
                status = "Failed.";
            }
            else if (report.WasCancelled)
            {
                status = "Cancelled.";
            }
            else if (report.HasProblems)
            {
                status = "Done - some items were skipped, see the details below.";
            }
            else
            {
                status = "Done.";
            }

            FinishOperation(status, report);
        }

        private void FinishOperation(string status, FillReport report)
        {
            StatusText = status;
            if (report != null)
            {
                ReportText = report.Format();
            }

            IsBusy = false;

            if (_isWindowHidden)
            {
                _isWindowHidden = false;
                RaiseEvent(PickingFinished);
            }
        }

        // ------------------------------------------------------------------ helpers

        private RelayCommand Register(RelayCommand command)
        {
            _commands.Add(command);
            return command;
        }

        private void RefreshCommands()
        {
            foreach (RelayCommand command in _commands)
            {
                command.RaiseCanExecuteChanged();
            }
        }

        private bool SetAndRefresh<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            bool changed = SetProperty(ref field, value, propertyName);
            if (changed)
            {
                RefreshCommands();
            }

            return changed;
        }

        private void RaiseEvent(EventHandler handler)
        {
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }
    }
}
