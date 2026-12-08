using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace SupportPlacing.Models
{
    /// <summary>Counters and messages collected during a run, shown to the user at the end.</summary>
    internal sealed class RunReport
    {
        private const int MaxErrorsShown = 5;
        private readonly Dictionary<string, int> _errors = new Dictionary<string, int>();

        public int CreatedCount { get; set; }
        public int DeletedCount { get; set; }
        public int RefreshedCount { get; set; }
        /// <summary>Positions skipped because there is no slab above (double pipes: or no second pipe beside the first one there).</summary>
        public int NoSlabCount { get; set; }
        public int FilteredCount { get; set; }
        public int NoSisterCount { get; set; }
        public int TooShortCount { get; set; }
        public int UnreadableCount { get; set; }
        /// <summary>Supports created but not locked to their element.</summary>
        public int NotLockedCount { get; set; }
        public bool IsCancelled { get; set; }
        public List<string> Notes { get; private set; }

        public RunReport()
        {
            Notes = new List<string>();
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
            if (NoSlabCount > 0) text.AppendLine("Positions skipped (no slab above, or for double pipes no second pipe there): " + NoSlabCount);
            if (FilteredCount > 0) text.AppendLine("Elements skipped by the filters: " + FilteredCount);
            if (TooShortCount > 0) text.AppendLine("Elements not longer than the minimum length: " + TooShortCount);
            if (NoSisterCount > 0) text.AppendLine("Pipes without a sister pipe: " + NoSisterCount);
            if (UnreadableCount > 0) text.AppendLine("Elements that could not be read: " + UnreadableCount);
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
