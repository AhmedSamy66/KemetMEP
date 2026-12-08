using System.Linq;
using Autodesk.Revit.DB;
using Cantilever.Helpers;
using Cantilever.Models;

namespace Cantilever.Services
{
    /// <summary>
    /// Finds walls with rays in a 3D view (what is hidden in that view is not found), in the project and in loaded links.
    /// Wall directions are turned into project coordinates with the link transform (the old add-in used the link's own coordinates,
    /// so a rotated link gave wrong rays).
    /// </summary>
    internal sealed class WallProbeService
    {
        private readonly Document _document;
        private readonly ReferenceIntersector _intersector;

        public WallProbeService(Document document, View3D view)
        {
            _document = document;
            _intersector = new ReferenceIntersector(new ElementCategoryFilter(BuiltInCategory.OST_Walls), FindReferenceTarget.Face, view);
            _intersector.FindReferencesInRevitLinks = true;
        }

        /// <summary>
        /// The nearest wall on either side of the element, looking square to it from <paramref name="point"/> (old "GetNearestWall").
        /// Null when there is no wall on either side.
        /// </summary>
        /// <param name="elementDirection">Horizontal direction of the element (unit length).</param>
        public WallTarget FindNearestWall(XYZ point, XYZ elementDirection)
        {
            XYZ side1 = new XYZ(elementDirection.Y, -elementDirection.X, 0.0);
            XYZ side2 = side1.Negate();

            Reference hit1 = FindNearestReference(point, side1);
            Reference hit2 = FindNearestReference(point, side2);

            Reference nearest;
            if (hit1 == null) nearest = hit2;
            else if (hit2 == null) nearest = hit1;
            else nearest = point.DistanceTo(hit1.GlobalPoint) <= point.DistanceTo(hit2.GlobalPoint) ? hit1 : hit2;

            return nearest == null ? null : ToWallTarget(nearest);
        }

        /// <summary>
        /// The face of <paramref name="wall"/> straight across from <paramref name="point"/> (square to the wall), first on one side, then
        /// on the other, as in the old add-in. Null when the wall is not there (for example a picked wall that is not beside the element).
        /// </summary>
        public WallFace FindFace(XYZ point, WallTarget wall)
        {
            XYZ along = GetWallDirection(wall, point);
            if (along == null) return null;

            XYZ side1 = new XYZ(along.Y, -along.X, 0.0);
            XYZ side2 = new XYZ(-along.Y, along.X, 0.0);
            return FindFaceOnSide(point, wall, side1) ?? FindFaceOnSide(point, wall, side2);
        }

        /// <summary>False when the wall is gone or its link is not loaded any more.</summary>
        public bool CanResolve(WallTarget wall)
        {
            Transform toHost;
            return ResolveWall(wall, out toHost) != null;
        }

        private Reference FindNearestReference(XYZ point, XYZ direction)
        {
            ReferenceWithContext hit = _intersector.FindNearest(point, direction);
            return hit == null ? null : hit.GetReference();
        }

        private WallFace FindFaceOnSide(XYZ point, WallTarget wall, XYZ side)
        {
            Reference face = _intersector.Find(point, side)
                .Select(hit => hit.GetReference())
                .Where(wall.Matches)
                .OrderBy(reference => point.DistanceTo(reference.GlobalPoint))
                .FirstOrDefault();
            if (face == null) return null;

            // The family is placed with its reference direction along the wall (old add-in: the ray turned back by 90 degrees).
            XYZ referenceDirection = new XYZ(side.Y, -side.X, 0.0);
            return new WallFace(face, face.GlobalPoint, referenceDirection);
        }

        /// <summary>Horizontal unit direction of the wall at the point, in project coordinates. Curved walls: the tangent nearest to the point.</summary>
        private XYZ GetWallDirection(WallTarget target, XYZ point)
        {
            Transform toHost;
            Wall wall = ResolveWall(target, out toHost);
            LocationCurve location = wall == null ? null : wall.Location as LocationCurve;
            if (location == null) return null;

            Curve curve = location.Curve;
            XYZ tangent;
            Line line = curve as Line;
            if (line != null)
            {
                tangent = line.Direction;
            }
            else
            {
                IntersectionResult projection = curve.Project(toHost.Inverse.OfPoint(point));
                if (projection == null) return null;
                tangent = curve.ComputeDerivatives(projection.Parameter, false).BasisX;
            }

            XYZ inHost = toHost.OfVector(tangent);
            XYZ flat = new XYZ(inHost.X, inHost.Y, 0.0);
            return flat.GetLength() < CantileverConstants.VerticalTolerance ? null : flat.Normalize();
        }

        private Wall ResolveWall(WallTarget target, out Transform toHost)
        {
            toHost = Transform.Identity;
            if (!target.IsLinked) return _document.GetElement(target.WallId) as Wall;

            RevitLinkInstance link = _document.GetElement(target.LinkInstanceId) as RevitLinkInstance;
            Document linkedDocument = link == null ? null : link.GetLinkDocument();
            if (linkedDocument == null) return null;

            toHost = link.GetTotalTransform();
            return linkedDocument.GetElement(target.WallId) as Wall;
        }

        /// <summary>The wall a ray hit, in the project or in a link (the old add-in failed on walls of the project itself).</summary>
        private WallTarget ToWallTarget(Reference reference)
        {
            Element element = _document.GetElement(reference.ElementId);
            RevitLinkInstance link = element as RevitLinkInstance;
            if (link == null)
            {
                return element is Wall ? new WallTarget(ElementId.InvalidElementId, element.Id, "Wall " + element.Id) : null;
            }

            Document linkedDocument = link.GetLinkDocument();
            if (linkedDocument == null || !(linkedDocument.GetElement(reference.LinkedElementId) is Wall)) return null;
            return new WallTarget(link.Id, reference.LinkedElementId, "Wall " + reference.LinkedElementId + " in " + link.Name);
        }
    }
}
