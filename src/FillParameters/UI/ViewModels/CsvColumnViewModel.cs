using System;
using KemetUI.Mvvm;

namespace FillParameters.UI.ViewModels
{
    /// <summary>One CSV column in the "parameter columns" list: its header (= parameter name) and a tick box.</summary>
    internal sealed class CsvColumnViewModel : ViewModelBase
    {
        private readonly Action _selectionChanged;
        private bool _isSelected;

        public CsvColumnViewModel(string name, bool isSelected, Action selectionChanged)
        {
            Name = name;
            _isSelected = isSelected;
            _selectionChanged = selectionChanged;
        }

        public string Name { get; }

        public bool IsSelected
        {
            get { return _isSelected; }
            set
            {
                if (SetProperty(ref _isSelected, value) && _selectionChanged != null)
                {
                    _selectionChanged();
                }
            }
        }
    }
}
