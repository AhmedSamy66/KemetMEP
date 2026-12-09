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

        public int PlacedCount { get; set; }
        public int TooShortCount { get; set; }
        /// <summary>Positions where no wall or column was found beside the element.</summary>
        public int NoWallCount { get; set; }
        public int VerticalCount { get; set; }
        /// <summary>Supports placed on a column (counted in <see cref="PlacedCount"/> too).</summary>
        public int OnColumnCount { get; set; }
        /// <summary>Positions where the wall is farther than the max arm length.</summary>
        public int TooFarCount { get; set; }
        public bool IsCancelled { get; set; }

        public void AddError(string message)
        {
            if (string.IsNullOrEmpty(message)) message = "Unknown error";
            int count;
            _errors.TryGetValue(message, out count);
            _errors[message] = count + 1;
        }

        public string ToText()
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine("Supports placed: " + PlacedCount);
            if (OnColumnCount > 0) text.AppendLine("  of them on columns: " + OnColumnCount);
            if (TooShortCount > 0) text.AppendLine("Elements not longer than the minimum length: " + TooShortCount);
            if (NoWallCount > 0) text.AppendLine("Positions skipped (no wall or column beside the element): " + NoWallCount);
            if (TooFarCount > 0) text.AppendLine("Positions skipped (the wall or column is farther than the max arm length): " + TooFarCount);
            if (VerticalCount > 0) text.AppendLine("Vertical elements skipped: " + VerticalCount);
            if (IsCancelled) text.AppendLine("The run was cancelled - everything done so far is kept (one Undo reverts it).");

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
