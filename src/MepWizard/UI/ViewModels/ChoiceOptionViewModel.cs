using KemetUI.Mvvm;

namespace MepWizard.UI.ViewModels
{
    /// <summary>One button of a segmented choice.</summary>
    internal sealed class ChoiceOptionViewModel : ViewModelBase
    {
        private readonly ChoiceSettingViewModel _owner;

        public ChoiceOptionViewModel(ChoiceSettingViewModel owner, string value)
        {
            _owner = owner;
            Value = value;
        }

        public string Value { get; }

        /// <summary>Radio-button group of the owning row, so two choice rows never uncheck each other.</summary>
        public string GroupName { get { return _owner.GroupName; } }

        public bool IsSelected
        {
            get { return _owner.SelectedValue == Value; }
            set { if (value) _owner.SelectedValue = Value; }
        }

        internal void NotifySelectionChanged()
        {
            OnPropertyChanged(nameof(IsSelected));
        }
    }
}
