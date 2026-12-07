using System;
using System.Windows;
using MepWizard.Config;

namespace MepWizard.UI.ViewModels
{
    /// <summary>
    /// Number row: an optional slider plus a text box that accepts typed values. Every value is clamped to the range;
    /// slider values are also rounded to the step. Invalid text restores the previous value.
    /// </summary>
    internal sealed class NumberSettingViewModel : SettingRowViewModel
    {
        private readonly Func<double> _get;
        private readonly Action<double> _set;
        private string _text;

        public NumberSettingViewModel(string label, string hint, ValueRange range, double step, string unit,
                                      Func<double> get, Action<double> set, bool hasSlider)
            : base(label, hint)
        {
            Range = range;
            Step = step;
            Unit = unit;
            HasSlider = hasSlider;
            _get = get;
            _set = set;
            _text = SettingValueText.FormatNumber(get());
        }

        public ValueRange Range { get; }

        public double Minimum { get { return Range.Min; } }

        public double Maximum { get { return Range.Max; } }

        public double Step { get; }

        public double LargeStep { get { return Step * 5; } }

        public string Unit { get; }

        public bool HasSlider { get; }

        public Visibility SliderVisibility { get { return HasSlider ? Visibility.Visible : Visibility.Collapsed; } }

        /// <summary>Bound to the slider.</summary>
        public double SliderValue
        {
            get { return Clamp(_get()); }
            set
            {
                double rounded = Clamp(Math.Round(value / Step) * Step);
                Store(rounded);
            }
        }

        /// <summary>Bound to the text box (updated when it loses focus or on Enter).</summary>
        public string Text
        {
            get { return _text; }
            set
            {
                double typed;
                if (SettingValueText.TryParseNumber(value, out typed)) Store(Clamp(typed));

                // shows the clamped value, or restores the old one when the text was invalid
                _text = SettingValueText.FormatNumber(_get());
                OnPropertyChanged();
            }
        }

        private void Store(double value)
        {
            _set(value);
            _text = SettingValueText.FormatNumber(value);
            OnPropertyChanged(nameof(Text));
            OnPropertyChanged(nameof(SliderValue));
        }

        private double Clamp(double value)
        {
            return Math.Max(Range.Min, Math.Min(Range.Max, value));
        }
    }
}
