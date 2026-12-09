using Autodesk.Revit.DB;

namespace Cantilever.Services
{
    /// <summary>Where a support goes: the wall or column face found by the ray, the hit point and the direction the family is placed with.</summary>
    internal sealed class HostFace
    {
        public HostFace(Reference face, XYZ hitPoint, XYZ referenceDirection, bool isColumn)
        {
            Face = face;
            HitPoint = hitPoint;
            ReferenceDirection = referenceDirection;
            IsColumn = isColumn;
        }

        /// <summary>Face of the wall or column (for a linked one: the link reference Revit can host on).</summary>
        public Reference Face { get; private set; }

        /// <summary>Host coordinates.</summary>
        public XYZ HitPoint { get; private set; }

        /// <summary>Along the face, horizontal; its sign depends on the side, as in the old add-in.</summary>
        public XYZ ReferenceDirection { get; private set; }

        /// <summary>The support goes on a column.</summary>
        public bool IsColumn { get; private set; }
    }
}
