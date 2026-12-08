using Autodesk.Revit.DB;
using SupportPlacing.Models;

namespace SupportPlacing.Services
{
    /// <summary>Casts rays upwards to find the slab (floors, including floors of linked models) above a point.</summary>
    internal sealed class SlabProbeService
    {
        private readonly ReferenceIntersector _intersector;

        public SlabProbeService(View3D view)
        {
            _intersector = new ReferenceIntersector(
                new ElementCategoryFilter(BuiltInCategory.OST_Floors),
                FindReferenceTarget.Face,
                view);
            _intersector.FindReferencesInRevitLinks = true;
        }

        /// <summary>Returns the nearest slab face above the point, or null when there is none.</summary>
        public SlabHit FindSlabAbove(XYZ origin)
        {
            ReferenceWithContext hit = _intersector.FindNearest(origin, XYZ.BasisZ);
            if (hit == null) return null;

            Reference face = hit.GetReference();
            return new SlabHit
            {
                Face = face,
                Point = face.GlobalPoint,
                Distance = origin.DistanceTo(face.GlobalPoint)
            };
        }
    }
}
