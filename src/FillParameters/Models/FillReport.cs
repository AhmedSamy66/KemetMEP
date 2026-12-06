using System.Collections.Generic;
using System.Text;

namespace FillParameters.Models
{
    /// <summary>
    /// Result of one operation: counters plus the reasons why elements or values were skipped.
    /// Identical reasons are counted instead of repeated, so a 5000-element run still gives a short report.
    /// </summary>
    internal sealed class FillReport
    {
        private const int MaxIssueLines = 12;

        private readonly Dictionary<string, int> _issueCounts = new Dictionary<string, int>();
        private readonly List<string> _issueOrder = new List<string>();
        private readonly List<string> _notes = new List<string>();

        public string Title { get; set; } = "Fill Parameters";

        public int ElementsPicked { get; set; }

        public int ElementsUpdated { get; set; }

        public int ValuesWritten { get; set; }

        public bool WasCancelled { get; set; }

        public string FatalError { get; set; }

        public bool HasProblems
        {
            get { return !string.IsNullOrEmpty(FatalError) || _issueOrder.Count > 0; }
        }

        public static FillReport Cancelled(string title)
        {
            return new FillReport { Title = title, WasCancelled = true };
        }

        public static FillReport Failed(string message)
        {
            return new FillReport { FatalError = message };
        }

        /// <summary>Records one skipped element / value. The same message is shown once with a counter.</summary>
        public void AddIssue(string message)
        {
            int count;
            if (_issueCounts.TryGetValue(message, out count))
            {
                _issueCounts[message] = count + 1;
                return;
            }

            _issueCounts[message] = 1;
            _issueOrder.Add(message);
        }

        /// <summary>Records an informational line (not a problem).</summary>
        public void AddNote(string message)
        {
            _notes.Add(message);
        }

        public string Format()
        {
            var text = new StringBuilder();

            if (!string.IsNullOrEmpty(FatalError))
            {
                text.AppendLine("Failed: " + FatalError);
                return text.ToString().TrimEnd();
            }

            if (WasCancelled)
            {
                text.AppendLine(Title + ": cancelled, nothing was changed.");
                return text.ToString().TrimEnd();
            }

            text.AppendLine(string.Format("{0}: {1} of {2} element(s) updated, {3} value(s) written.",
                Title, ElementsUpdated, ElementsPicked, ValuesWritten));

            foreach (string note in _notes)
            {
                text.AppendLine("- " + note);
            }

            if (_issueOrder.Count > 0)
            {
                text.AppendLine("Skipped / problems:");
                int shown = 0;
                foreach (string message in _issueOrder)
                {
                    if (shown == MaxIssueLines)
                    {
                        text.AppendLine(string.Format("  ... and {0} more kind(s) of problem.", _issueOrder.Count - MaxIssueLines));
                        break;
                    }

                    text.AppendLine(string.Format("  - {0} (x{1})", message, _issueCounts[message]));
                    shown++;
                }
            }

            return text.ToString().TrimEnd();
        }
    }
}
