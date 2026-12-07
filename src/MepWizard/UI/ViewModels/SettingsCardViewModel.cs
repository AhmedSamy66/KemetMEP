using System.Collections.Generic;

namespace MepWizard.UI.ViewModels
{
    /// <summary>A card with a small heading that groups related rows.</summary>
    internal sealed class SettingsCardViewModel
    {
        private readonly List<SettingRowViewModel> _rows = new List<SettingRowViewModel>();

        public SettingsCardViewModel(string heading)
        {
            Heading = heading.ToUpperInvariant();
        }

        public string Heading { get; }

        public IReadOnlyList<SettingRowViewModel> Rows { get { return _rows; } }

        /// <summary>Adds the row and returns it, so a caller can keep it (for example to link it to a switch).</summary>
        public T Add<T>(T row) where T : SettingRowViewModel
        {
            row.ShowSeparator = _rows.Count > 0;
            _rows.Add(row);
            return row;
        }
    }
}
