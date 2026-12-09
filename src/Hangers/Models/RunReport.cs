using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Hangers.Models
{
    /// <summary>Counters and messages collected during a run, shown to the user at the end.</summary>
    internal sealed class RunReport
    {
        private const int MaxErrorsShown = 5;
        private readonly Dictionary<string, int> _errors = new Dictionary<string, int>();

        public int CreatedCount { get; set; }
        public int DeletedCount { get; set; }
        public int RefreshedCount { get; set; }
        /// <summary>Positions skipped because there is no slab or beam above.</summary>
        public int NoSlabCount { get; set; }
        /// <summary>Positions skipped because only one of the two rods has a slab or beam above.</summary>
        public int OneRodWithoutSlabCount { get; set; }
        /// <summary>Double pipes: positions skipped because no second pipe is beside the first one there.</summary>
        public int NoSisterHereCount { get; set; }
        /// <summary>Create: straight runs left alone because they already have supports (Update completes them).</summary>
        public int AlreadySupportedCount { get; set; }
        /// <summary>Supports hung from a beam instead of the slab.</summary>
        public int OnBeamCount { get; set; }
        public int FilteredCount { get; set; }
        public int NoSisterCount { get; set; }
        public int TooShortCount { get; set; }
        /// <summary>Elements with no straight axis Revit can give (curved, too short, round ducts in the Ducts category).</summary>
        public int UnreadableCount { get; set; }
        /// <summary>Vertical elements (risers): nothing to hang them from.</summary>
        public int VerticalCount { get; set; }
        /// <summary>Supports created but not locked to their element.</summary>
        public int NotLockedCount { get; set; }
        public bool IsCancelled { get; set; }
        public List<string> Notes { get; private set; }

        public RunReport()
        {
            Notes = new List<string>();
        }

        public void CountSkip(PlacementSkip skip)
        {
            switch (skip)
            {
                case PlacementSkip.OneRodWithoutSlab: OneRodWithoutSlabCount++; break;
                case PlacementSkip.NoSister: NoSisterHereCount++; break;
                default: NoSlabCount++; break;
            }
        }

        public void AddError(string message)
        {
            if (string.IsNullOrEmpty(message)) message = "Unknown error";
            int count;
            _errors.TryGetValue(message, out count);
            _errors[message] = count + 1;
        }

        public string ToText(RunMode mode)
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine("Supports created: " + CreatedCount);
            if (mode == RunMode.Update)
            {
                text.AppendLine("Supports deleted: " + DeletedCount);
                text.AppendLine("Supports refreshed (new size / insulation / slope): " + RefreshedCount);
            }
            if (AlreadySupportedCount > 0) text.AppendLine("Straight runs skipped - they already have supports (Update completes them): " + AlreadySupportedCount);
            if (OnBeamCount > 0) text.AppendLine("Supports hung from a beam (it is under the slab there): " + OnBeamCount);
            if (NoSlabCount > 0) text.AppendLine("Positions skipped - no slab or beam above: " + NoSlabCount);
            if (OneRodWithoutSlabCount > 0) text.AppendLine("Positions skipped - only one rod has a slab or beam above (slab edge, opening): " + OneRodWithoutSlabCount);
            if (NoSisterHereCount > 0) text.AppendLine("Positions skipped - no second pipe beside the first one there: " + NoSisterHereCount);
            if (FilteredCount > 0) text.AppendLine("Elements skipped by the filters: " + FilteredCount);
            if (TooShortCount > 0) text.AppendLine("Straight runs not longer than the minimum length: " + TooShortCount);
            if (NoSisterCount > 0) text.AppendLine("Pipes without a sister pipe: " + NoSisterCount);
            if (VerticalCount > 0) text.AppendLine("Vertical elements skipped: " + VerticalCount);
            if (UnreadableCount > 0) text.AppendLine("Elements skipped (curved, too short or round ducts): " + UnreadableCount);
            if (NotLockedCount > 0) text.AppendLine("Supports created but not locked to their element: " + NotLockedCount);
            if (IsCancelled) text.AppendLine("The run was cancelled - everything done so far is kept (one Undo reverts it).");

            foreach (string note in Notes) text.AppendLine(note);

            if (_errors.Count > 0)
            {
                text.AppendLine();
                text.AppendLine("Errors:");
                foreach (KeyValuePair<string, int> error in _errors.OrderByDescending(e => e.Value).Take(MaxErrorsShown))
                    text.AppendLine("  " + error.Value + " x " + error.Key);
            }
            return text.ToString().TrimEnd();
        }
    }
}
