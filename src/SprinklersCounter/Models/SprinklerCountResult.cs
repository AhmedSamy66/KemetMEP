using System.Collections.Generic;
using Autodesk.Revit.DB;

namespace SprinklersCounter.Models
{
    /// <summary>Everything the result window needs. Holds ElementIds only, never Element objects.</summary>
    internal sealed class SprinklerCountResult
    {
        public SprinklerCountResult(
            string pipeDescription,
            IList<ElementId> sprinklerIds,
            IList<SprinklerTypeCount> countByType,
            int networkElementCount,
            string documentKey)
        {
            PipeDescription = pipeDescription;
            SprinklerIds = new List<ElementId>(sprinklerIds);
            CountByType = new List<SprinklerTypeCount>(countByType);
            NetworkElementCount = networkElementCount;
            DocumentKey = documentKey;
        }

        /// <summary>Short description of the picked pipe, e.g. "50 mm pipe, Wet Sprinkler 1".</summary>
        public string PipeDescription { get; private set; }

        public IList<ElementId> SprinklerIds { get; private set; }

        /// <summary>Which project the ids belong to (see DocumentIdentity): the same id can exist in another open project.</summary>
        public string DocumentKey { get; private set; }

        public int TotalCount
        {
            get { return SprinklerIds.Count; }
        }

        public IList<SprinklerTypeCount> CountByType { get; private set; }

        /// <summary>Pipes, fittings and accessories that were walked through (sprinklers are not included).</summary>
        public int NetworkElementCount { get; private set; }
    }
}
