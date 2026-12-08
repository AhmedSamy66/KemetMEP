using System;
using System.Collections.Generic;

namespace Cantilever.Helpers
{
    /// <summary>
    /// Pure maths (no Revit API): decides WHERE along an element the supports go. Every value is a distance from the start of the element.
    /// The same rules as the old add-in and as Hangers.
    /// </summary>
    internal static class SupportLayoutHelper
    {
        /// <summary>
        ///  length &lt;= minLength : no support.
        ///  length &lt;= maxLength : one support in the middle.
        ///  otherwise            : first / last support at <paramref name="distanceFromEnds"/> from the ends,
        ///                         the rest evenly spaced between them, never more than <paramref name="maxSpacing"/> apart.
        /// </summary>
        public static List<double> CreateLayout(double length, double minLength, double maxLength, double distanceFromEnds, double maxSpacing)
        {
            List<double> distances = new List<double>();
            if (length <= minLength) return distances;

            if (length <= maxLength)
            {
                distances.Add(length / 2.0);
                return distances;
            }

            double span = length - 2.0 * distanceFromEnds;
            if (span <= CantileverConstants.LengthTolerance)
            {
                // The two end supports would meet or cross (the old add-in failed here): one support in the middle instead.
                distances.Add(length / 2.0);
                return distances;
            }

            int segments = (int)Math.Ceiling(span / maxSpacing - CantileverConstants.LengthTolerance);
            if (segments < 1) segments = 1;

            for (int i = 0; i <= segments; i++)
                distances.Add(distanceFromEnds + span * i / segments);

            return distances;
        }
    }
}
