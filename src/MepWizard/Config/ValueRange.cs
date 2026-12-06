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

    /// <summary>Allowed ranges of every numeric setting.</summary>
    internal static class SettingLimits
    {
        // general
        public static readonly ValueRange DefaultLengthMm = new ValueRange(1, 1e6);
        public static readonly ValueRange MinLengthMm = new ValueRange(1, 1e5);
        public static readonly ValueRange DefaultDrainSlopePercent = new ValueRange(0, 30);
        public static readonly ValueRange PickRadiusPx = new ValueRange(3, 40);
        public static readonly ValueRange GridSnapMm = new ValueRange(0, 1e5);
        public static readonly ValueRange ElementSnapPx = new ValueRange(2, 60);
        public static readonly ValueRange ElementSnapLateralM = new ValueRange(0.1, 1000);

        // gizmo
        public static readonly ValueRange GizmoRadiusPx = new ValueRange(30, 400);
        public static readonly ValueRange AngleStepDeg = new ValueRange(5, 90);
        public static readonly ValueRange MajorStepDeg = new ValueRange(5, 180);

        // branch
        public static readonly ValueRange RingScale = new ValueRange(1, 5);
        public static readonly ValueRange SpokeLengthDiameters = new ValueRange(0.5, 10);
        public static readonly ValueRange MinRingPx = new ValueRange(6, 200);
        public static readonly ValueRange LinePx = new ValueRange(1, 8);
    }
}
