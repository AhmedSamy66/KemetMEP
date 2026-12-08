using Autodesk.Revit.DB;

namespace Cantilever.Services
{
    /// <summary>Where a support goes: the wall face found by the ray, the hit point and the direction the family is placed with.</summary>
    internal sealed class WallFace
    {
        public WallFace(Reference face, XYZ hitPoint, XYZ referenceDirection)
        {
            Face = face;
            HitPoint = hitPoint;
            ReferenceDirection = referenceDirection;
        }

        /// <summary>Face of the wall (for a linked wall: the link reference Revit can host on).</summary>
        public Reference Face { get; private set; }

        /// <summary>Host coordinates.</summary>
        public XYZ HitPoint { get; private set; }

        /// <summary>Along the wall, horizontal; its sign depends on the side of the wall, as in the old add-in.</summary>
        public XYZ ReferenceDirection { get; private set; }
    }
}
