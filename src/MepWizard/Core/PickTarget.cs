using Autodesk.Revit.DB;

namespace MepWizard.Core
{
    /// <summary>
    /// What the user is pointing at / has chosen: "start here, go in this direction".
    /// Each tool derives its own hit type so its renderer can still find the exact tick / spoke.
    /// </summary>
    internal abstract class PickTarget
    {
        public ElementId CurveId;    // element the new element starts from
        public MepKind Kind;
        public XYZ Origin;           // start point of the new element
        public XYZ Direction;        // unit direction of the new element (includes the drain slope when relevant)

        /// <summary>Optional first line of the length tooltip (for example the drain slope), or null.</summary>
        public abstract string Note { get; }

        /// <summary>True when both targets point at the same tick / spoke (hover change detection).</summary>
        public abstract bool IsSameAs(PickTarget other);
    }
}
