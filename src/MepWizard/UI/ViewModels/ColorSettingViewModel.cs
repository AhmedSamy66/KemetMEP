using System;

namespace MepWizard.UI.ViewModels
{
    /// <summary>Colour row: a swatch plus a #RRGGBB text box. Invalid text restores the previous colour.</summary>
    internal sealed class ColorSettingViewModel : SettingRowViewModel
    {
        public const int HexTextLength = 7;

        private readonly Func<string> _get;
        private readonly Action<string> _set;

        public ColorSettingViewModel(string label, Func<string> get, Action<string> set)
            : base(label, null)
        {
            _get = get;
            _set = set;
        }

        /// <summary>Bound to the text box (updated when it loses focus or on Enter).</summary>
        public string Text
        {
            get { return _get(); }
            set
            {
                string hex;
                if (SettingValueText.TryNormalizeColor(value, out hex)) _set(hex);
                OnPropertyChanged();
                OnPropertyChanged(nameof(Swatch));
            }
        }

        /// <summary>
        /// The colour the user chose, for the swatch (the value itself is user data, not a theme colour).
        /// Null for an invalid stored value, so the swatch stays empty instead of failing.
        /// </summary>
        public string Swatch
        {
            get
            {
                string hex;
                return SettingValueText.TryNormalizeColor(_get(), out hex) ? hex : null;
            }
        }

        public int MaxLength { get { return HexTextLength; } }
    }
}
