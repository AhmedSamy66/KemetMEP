using System.Collections.Generic;
using Autodesk.Revit.DB;

namespace Hangers.Models
{
    /// <summary>A loaded Revit link, with how many ducts, pipes and cable trays it holds (the window lists only links that have some).</summary>
    public sealed class LinkItem
    {
        public LinkItem(ElementId id, string name, IDictionary<SupportCategory, int> counts)
        {
            Id = id;
            Name = name;
            Counts = counts;
        }

        public ElementId Id { get; private set; }
        public string Name { get; private set; }

        /// <summary>Elements of each category in the link (both pipe categories count the pipes).</summary>
        public IDictionary<SupportCategory, int> Counts { get; private set; }

        public int CountOf(SupportCategory category)
        {
            int count;
            return Counts.TryGetValue(category, out count) ? count : 0;
        }
    }
}
