using System;
using SupportPlacing.Models;

namespace SupportPlacing.Helpers
{
    /// <summary>The min / max dimension, slope and degree filters of the dialog.</summary>
    internal static class SupportFilterHelper
    {
        public static bool PassesFilters(SupportTarget target, SupportSettings settings)
        {
            if (settings.UseMinDimension && target.FilterDimension < settings.MinDimension) return false;
            if (settings.UseMaxDimension && target.FilterDimension > settings.MaxDimension) return false;

            if (settings.Category == SupportCategory.CableTray)
            {
                if (settings.UseMinDegree && target.SlopeDegrees < settings.MinDegree) return false;
                if (settings.UseMaxDegree && target.SlopeDegrees > settings.MaxDegree) return false;
            }
            else
            {
                double slope = Math.Abs(target.Slope);
                if (settings.UseMinSlope && slope < settings.MinSlope) return false;
                if (settings.UseMaxSlope && slope > settings.MaxSlope) return false;
            }
            return true;
        }
    }
}
