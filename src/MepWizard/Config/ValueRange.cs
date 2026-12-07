using System;

namespace MepWizard.Config
{
    /// <summary>Inclusive numeric range. One definition feeds both the sanitizer and the settings window.</summary>
    internal readonly struct ValueRange
    {
        public readonly double Min, Max;

        public ValueRange(double min, double max) { Min = min; Max = max; }

        public double Clamp(double v, double fallback)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return fallback;
            return Math.Max(Min, Math.Min(Max, v));
        }
    }
}
