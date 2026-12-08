using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Cantilever.Models
{
    /// <summary>Counters and messages collected during a run, shown in the window at the end.</summary>
    public sealed class RunReport
    {
        private const int MaxErrorsShown = 5;
        private readonly Dictionary<string, int> _errors = new Dictionary<string, int>();

        public RunReport()
        {
            Notes = new List<string>();
        }

        public int PlacedCount { get; set; }
        public int TooShortCount { get; set; }
        /// <summary>Positions where no wall was found beside the element (or, with a picked wall, where the picked wall is not beside it).</summary>
        public int NoWallCount { get; set; }
        public int VerticalCount { get; set; }
        public bool IsCancelled { get; set; }
        public List<string> Notes { get; private set; }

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
            text.AppendLine("Supports placed: " + PlacedCount);
            if (TooShortCount > 0) text.AppendLine("Elements not longer than the minimum length: " + TooShortCount);
            if (NoWallCount > 0)
            {
                text.AppendLine(mode == RunMode.PickedWallAndElement
                    ? "Positions skipped (the picked wall is not beside the element there): " + NoWallCount
                    : "Positions skipped (no wall beside the element): " + NoWallCount);
            }
            if (VerticalCount > 0) text.AppendLine("Vertical elements skipped: " + VerticalCount);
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
