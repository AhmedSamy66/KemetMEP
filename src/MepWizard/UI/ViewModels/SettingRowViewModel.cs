using System.Windows;
using KemetUI.Mvvm;

namespace MepWizard.UI.ViewModels
{
    /// <summary>One row of a settings card: a label and an optional help line on the left, the control on the right.</summary>
    internal abstract class SettingRowViewModel : ViewModelBase
    {
        private bool _isEnabled = true;
        private bool _showSeparator;

        protected SettingRowViewModel(string label, string hint)
        {
            Label = label;
            Hint = hint;
        }

        public string Label { get; }

        public string Hint { get; }

        public Visibility HintVisibility { get { return string.IsNullOrEmpty(Hint) ? Visibility.Collapsed : Visibility.Visible; } }

        /// <summary>False while the switch this row depends on is off.</summary>
        public bool IsEnabled
        {
            get { return _isEnabled; }
            set { SetProperty(ref _isEnabled, value); }
        }

        /// <summary>Hairline above the row; every row except the first of its card has one.</summary>
        public bool ShowSeparator
        {
            get { return _showSeparator; }
            set
            {
                if (SetProperty(ref _showSeparator, value)) OnPropertyChanged(nameof(SeparatorVisibility));
            }
        }

        public Visibility SeparatorVisibility { get { return _showSeparator ? Visibility.Visible : Visibility.Collapsed; } }
    }
}
