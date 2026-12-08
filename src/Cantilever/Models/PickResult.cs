using Autodesk.Revit.DB;

namespace Cantilever.Models
{
    /// <summary>The outcome of one pick, sent back to the window by the pick handler.</summary>
    public sealed class PickResult
    {
        public PickKind Kind { get; set; }

        /// <summary>The user pressed Esc: the previous pick stays.</summary>
        public bool IsCancelled { get; set; }

        /// <summary>Why the pick could not be done (shown in the window), or null.</summary>
        public string Error { get; set; }

        /// <summary>Set for <see cref="PickKind.Wall"/>.</summary>
        public WallTarget Wall { get; set; }

        /// <summary>Set for <see cref="PickKind.MepElement"/>.</summary>
        public ElementId ElementId { get; set; }

        /// <summary>What the window shows for the picked object.</summary>
        public string Display { get; set; }
    }
}
