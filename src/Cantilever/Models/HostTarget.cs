using Autodesk.Revit.DB;

namespace Cantilever.Models
{
    /// <summary>
    /// A wall or a column the supports are hosted on, by id only (elements are never kept between runs): either an element of a linked
    /// model (<see cref="LinkInstanceId"/> = the link instance) or of the project itself (<see cref="LinkInstanceId"/> invalid).
    /// </summary>
    public sealed class HostTarget
    {
        public HostTarget(ElementId linkInstanceId, ElementId elementId, bool isColumn)
        {
            LinkInstanceId = linkInstanceId ?? ElementId.InvalidElementId;
            ElementId = elementId;
            IsColumn = isColumn;
        }

        public ElementId LinkInstanceId { get; private set; }
        public ElementId ElementId { get; private set; }

        /// <summary>A structural or architectural column (else a wall).</summary>
        public bool IsColumn { get; private set; }

        public bool IsLinked
        {
            get { return LinkInstanceId != ElementId.InvalidElementId; }
        }

        /// <summary>True when a reference found by a ray (host coordinates, links included) is a face of this element.</summary>
        public bool Matches(Reference reference)
        {
            if (IsLinked) return reference.ElementId == LinkInstanceId && reference.LinkedElementId == ElementId;
            return reference.ElementId == ElementId && reference.LinkedElementId == ElementId.InvalidElementId;
        }
    }
}
