using Autodesk.Revit.DB;
using Hangers.Models;

namespace Hangers.Services
{
    /// <summary>
    /// Casts rays upwards to find what a rod hangs from above a point: the slab (floors) or a beam under it (Structural Framing), in the
    /// project and in linked models, as far as they are visible in the 3D view. The nearest one wins, so a rod never runs through a beam
    /// (the old add-in looked at floors only).
    /// </summary>
    internal sealed class SlabProbeService
    {
        private readonly Document _document;
        private readonly ReferenceIntersector _intersector;

        public SlabProbeService(Document document, View3D view)
        {
            _document = document;
            ElementFilter slabsAndBeams = new LogicalOrFilter(
                new ElementCategoryFilter(BuiltInCategory.OST_Floors),
                new ElementCategoryFilter(BuiltInCategory.OST_StructuralFraming));
            _intersector = new ReferenceIntersector(slabsAndBeams, FindReferenceTarget.Face, view);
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
                Distance = origin.DistanceTo(face.GlobalPoint),
                IsBeam = IsBeam(face)
            };
        }

        private bool IsBeam(Reference reference)
        {
            Element element = _document.GetElement(reference.ElementId);
            RevitLinkInstance link = element as RevitLinkInstance;
            if (link != null)
            {
                Document linkedDocument = link.GetLinkDocument();
                element = linkedDocument == null ? null : linkedDocument.GetElement(reference.LinkedElementId);
            }
            return element != null && element.Category != null
                && element.Category.Id.Equals(new ElementId(BuiltInCategory.OST_StructuralFraming));
        }
    }
}
