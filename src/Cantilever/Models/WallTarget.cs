using Autodesk.Revit.DB;

namespace Cantilever.Models
{
    /// <summary>
    /// A wall the supports are hosted on, by id only (elements are never kept between runs): either a wall of a linked model
    /// (<see cref="LinkInstanceId"/> = the link instance) or a wall of the project itself (<see cref="LinkInstanceId"/> invalid).
    /// </summary>
    public sealed class WallTarget
    {
        public WallTarget(ElementId linkInstanceId, ElementId wallId, string display)
        {
            LinkInstanceId = linkInstanceId ?? ElementId.InvalidElementId;
            WallId = wallId;
            Display = display;
        }

        public ElementId LinkInstanceId { get; private set; }
        public ElementId WallId { get; private set; }
        public string Display { get; private set; }

        public bool IsLinked
        {
            get { return LinkInstanceId != ElementId.InvalidElementId; }
        }

        /// <summary>True when a reference found by a ray (host coordinates, links included) is a face of this wall.</summary>
        public bool Matches(Reference reference)
        {
            if (IsLinked) return reference.ElementId == LinkInstanceId && reference.LinkedElementId == WallId;
            return reference.ElementId == WallId && reference.LinkedElementId == ElementId.InvalidElementId;
        }
    }
}
