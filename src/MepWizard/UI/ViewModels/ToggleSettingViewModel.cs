using System;
using System.Collections.Generic;

namespace MepWizard.UI.ViewModels
{
    /// <summary>On / off switch row. Rows linked with <see cref="Controls"/> are enabled only while the switch is on.</summary>
    internal sealed class ToggleSettingViewModel : SettingRowViewModel
    {
        private readonly Func<bool> _get;
        private readonly Action<bool> _set;
        private readonly List<SettingRowViewModel> _dependents = new List<SettingRowViewModel>();

        public ToggleSettingViewModel(string label, string hint, Func<bool> get, Action<bool> set)
            : base(label, hint)
        {
            _get = get;
            _set = set;
        }

        public bool IsOn
        {
            get { return _get(); }
            set
            {
                if (value == _get()) return;
                _set(value);
                OnPropertyChanged();
                UpdateDependents();
            }
        }

        /// <summary>Makes the given rows depend on this switch.</summary>
        public void Controls(params SettingRowViewModel[] dependents)
        {
            _dependents.AddRange(dependents);
            UpdateDependents();
        }

        private void UpdateDependents()
        {
            bool on = _get();
            foreach (SettingRowViewModel row in _dependents) row.IsEnabled = on;
        }
    }
}
