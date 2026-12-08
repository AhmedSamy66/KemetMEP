using System;
using System.Collections.Generic;

namespace SupportPlacing.Helpers
{
    /// <summary>
    /// Pure maths (no Revit API): decides WHERE along an element the supports go.
    /// Every value is a distance from the start of the element.
    /// </summary>
    internal static class SupportLayoutHelper
    {
        /// <summary>
        ///  length &lt;= minLength : no support.
        ///  length &lt;= maxLength : one support in the middle.
        ///  otherwise            : first / last support at "distanceFrom" from the ends,
        ///                         evenly spaced between them with spacing &lt;= distanceBetween.
        /// </summary>
        public static List<double> CreateInitialLayout(double length, double minLength, double maxLength,
                                                       double distanceFrom, double distanceBetween)
        {
            List<double> distances = new List<double>();
            if (length <= minLength) return distances;

            if (length <= maxLength)
            {
                distances.Add(length / 2.0);
                return distances;
            }

            double span = length - 2.0 * distanceFrom;
            if (span <= SupportConstants.LengthTolerance)
            {
                // the two end supports would cross each other: one support in the middle instead
                distances.Add(length / 2.0);
                return distances;
            }

            int segments = (int)Math.Ceiling(span / distanceBetween - SupportConstants.LengthTolerance);
            if (segments < 1) segments = 1;

            for (int i = 0; i <= segments; i++)
                distances.Add(distanceFrom + span * i / segments);

            return distances;
        }

        /// <summary>
        /// Given the supports that already exist (sorted distances from the element start), returns the extra
        /// positions needed so that no gap (start to first, between supports, last to end) exceeds distanceBetween.
        /// </summary>
        public static List<double> CreateGapFillLayout(IList<double> existingSorted, double length, double distanceBetween)
        {
            List<double> distances = new List<double>();

            List<double> bounds = new List<double>();
            bounds.Add(0.0);
            bounds.AddRange(existingSorted);
            bounds.Add(length);

            for (int i = 0; i < bounds.Count - 1; i++)
            {
                double gapStart = bounds[i];
                double gap = bounds[i + 1] - gapStart;
                if (gap <= distanceBetween + SupportConstants.LengthTolerance) continue;

                int extraCount = (int)Math.Ceiling(gap / distanceBetween - SupportConstants.LengthTolerance) - 1;
                for (int k = 1; k <= extraCount; k++)
                    distances.Add(gapStart + gap * k / (extraCount + 1));
            }

            return distances;
        }
    }
}
