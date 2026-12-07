using System;
using System.Collections.Generic;
using System.Linq;

namespace MepWizard.UI.ViewModels
{
    /// <summary>Row with 2-4 exclusive options shown as a segmented button group (Auto / Light / Dark).</summary>
    internal sealed class ChoiceSettingViewModel : SettingRowViewModel
    {
        private readonly Func<string> _get;
        private readonly Action<string> _set;
        private string _selectedValue;

        public ChoiceSettingViewModel(string label, string hint, IEnumerable<string> values, Func<string> get, Action<string> set)
            : base(label, hint)
        {
            _get = get;
            _set = set;
            GroupName = Guid.NewGuid().ToString("N");
            Options = values.Select(v => new ChoiceOptionViewModel(this, v)).ToList();

            // a value that is not one of the options (old or hand-edited file) shows the first option
            string current = get();
            ChoiceOptionViewModel match = Options.FirstOrDefault(o => string.Equals(o.Value, current, StringComparison.OrdinalIgnoreCase));
            _selectedValue = (match ?? Options[0]).Value;
        }

        public IReadOnlyList<ChoiceOptionViewModel> Options { get; }

        public string GroupName { get; }

        public string SelectedValue
        {
            get { return _selectedValue; }
            set
            {
                if (!SetProperty(ref _selectedValue, value)) return;
                _set(value);
                foreach (ChoiceOptionViewModel option in Options) option.NotifySelectionChanged();
            }
        }
    }
}
