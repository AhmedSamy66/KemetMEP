using System;
using System.Collections.Generic;

namespace KemetKit
{
    /// <summary>
    /// Pure maths (no Revit API): WHERE along an element (or a straight run) the supports go. Every value is a distance from its start,
    /// in any one length unit (the add-ins use feet). One copy for every support add-in (Hangers, Cantilever): the same rules
    /// everywhere, fixed in one place (before: the same code was written in each add-in).
    /// </summary>
    internal static class SupportLayout
    {
        /// <summary>General tolerance for the comparisons.</summary>
        private const double Tolerance = 1e-6;

        /// <summary>Update never adds an end support closer than this to an existing one (100 mm, in feet).</summary>
        private const double MinSeparation = 100.0 / 304.8;

        /// <summary>
        ///  length &lt;= minLength : no support.
        ///  length &lt;= maxLength : one support in the middle.
        ///  otherwise            : first / last support at <paramref name="distanceFromEnds"/> from the ends,
        ///                         the rest evenly spaced between them, never more than <paramref name="maxSpacing"/> apart.
        /// </summary>
        public static List<double> Create(double length, double minLength, double maxLength, double distanceFromEnds, double maxSpacing)
        {
            List<double> distances = new List<double>();
            if (length <= minLength) return distances;

            if (length <= maxLength)
            {
                distances.Add(length / 2.0);
                return distances;
            }

            double span = length - 2.0 * distanceFromEnds;
            if (span <= Tolerance)
            {
                // The two end supports would meet or cross (the old add-ins failed here): one support in the middle instead.
                distances.Add(length / 2.0);
                return distances;
            }

            int segments = (int)Math.Ceiling(span / maxSpacing - Tolerance);
            if (segments < 1) segments = 1;

            for (int i = 0; i <= segments; i++)
                distances.Add(distanceFromEnds + span * i / segments);

            return distances;
        }

        /// <summary>
        /// Given the supports that already exist (sorted distances from the start), returns the extra positions an update adds.
        /// Longer than maxLength: the Create rule at the ends - when the element grew, a support goes at distanceFromEnds from the new
        /// end (unless it would come closer than distanceFromEnds, at least 100 mm, to an existing support); then every gap between
        /// supports longer than maxSpacing is filled evenly. Not longer: no gap (ends included) longer than maxSpacing.
        /// </summary>
        public static List<double> FillGaps(IList<double> existingSorted, double length, double distanceFromEnds,
                                            double maxSpacing, double maxLength)
        {
            List<double> distances = new List<double>();
            List<double> bounds = new List<double>(existingSorted);

            if (length > maxLength && existingSorted.Count > 0)
            {
                double minSeparation = Math.Max(distanceFromEnds, MinSeparation) - Tolerance;
                double startSupport = distanceFromEnds;
                double endSupport = length - distanceFromEnds;
                if (existingSorted[0] - startSupport >= minSeparation) distances.Add(startSupport);
                if (endSupport - existingSorted[existingSorted.Count - 1] >= minSeparation) distances.Add(endSupport);
                bounds.AddRange(distances);
                bounds.Sort();
            }
            else
            {
                bounds.Insert(0, 0.0);
                bounds.Add(length);
            }

            for (int i = 0; i < bounds.Count - 1; i++)
            {
                double gapStart = bounds[i];
                double gap = bounds[i + 1] - gapStart;
                if (gap <= maxSpacing + Tolerance) continue;

                int extraCount = (int)Math.Ceiling(gap / maxSpacing - Tolerance) - 1;
                for (int k = 1; k <= extraCount; k++)
                    distances.Add(gapStart + gap * k / (extraCount + 1));
            }

            return distances;
        }
    }
}
