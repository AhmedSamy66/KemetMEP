using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Cantilever.Helpers;
using Cantilever.Models;

namespace Cantilever.Services
{
    /// <summary>
    /// Finds the wall or column a support goes on, with rays in a 3D view (what is hidden in that view is not found), in the project
    /// and in loaded links. Directions are turned into project coordinates with the link transform (the old add-in used the link's own
    /// coordinates, so a rotated link gave wrong rays).
    /// Columns (structural and architectural) are hosts like walls (old: rays saw walls only, so an arm went through a column, or a
    /// support in front of a column went on a wall behind it). Round and steel columns are ignored: the rays go through them as if they
    /// were not there, and no support goes on them.
    /// </summary>
    internal sealed class HostProbeService
    {
        private static readonly ElementId StructuralColumnsId = new ElementId(BuiltInCategory.OST_StructuralColumns);
        private static readonly ElementId ColumnsId = new ElementId(BuiltInCategory.OST_Columns);

        private readonly Document _document;
        private readonly ReferenceIntersector _intersector;
        // Round / steel or not, per column ("link id/element id"): the geometry is read once per run.
        private readonly Dictionary<string, bool> _ignoredColumns = new Dictionary<string, bool>();

        public HostProbeService(Document document, View3D view)
        {
            _document = document;
            ElementMulticategoryFilter filter = new ElementMulticategoryFilter(new List<BuiltInCategory>
            {
                BuiltInCategory.OST_Walls, BuiltInCategory.OST_StructuralColumns, BuiltInCategory.OST_Columns
            });
            _intersector = new ReferenceIntersector(filter, FindReferenceTarget.Face, view);
            _intersector.FindReferencesInRevitLinks = true;
        }

        /// <summary>
        /// The nearest wall or column on either side of the element, looking square to it from <paramref name="point"/> (old
        /// "GetNearestWall"). Null when there is none on either side.
        /// </summary>
        /// <param name="elementDirection">Horizontal direction of the element (unit length).</param>
        public HostTarget FindNearestHost(XYZ point, XYZ elementDirection)
        {
            XYZ side1 = new XYZ(elementDirection.Y, -elementDirection.X, 0.0);
            XYZ side2 = side1.Negate();

            Reference hit1 = FindNearestReference(point, side1);
            Reference hit2 = FindNearestReference(point, side2);

            Reference nearest;
            if (hit1 == null) nearest = hit2;
            else if (hit2 == null) nearest = hit1;
            else nearest = point.DistanceTo(hit1.GlobalPoint) <= point.DistanceTo(hit2.GlobalPoint) ? hit1 : hit2;

            return nearest == null ? null : ToHostTarget(nearest);
        }

        /// <summary>
        /// The face of <paramref name="host"/> straight across from <paramref name="point"/> (square to the wall or to the column face),
        /// first on one side, then on the other, as in the old add-in. A column standing in front of that face takes the support
        /// instead. Null when the host is not there.
        /// </summary>
        public HostFace FindFace(XYZ point, HostTarget host)
        {
            XYZ along = host.IsColumn ? GetColumnFaceDirection(host, point) : GetWallDirection(host, point);
            if (along == null) return null;

            XYZ side1 = new XYZ(along.Y, -along.X, 0.0);
            XYZ side2 = new XYZ(-along.Y, along.X, 0.0);
            return FindFaceOnSide(point, host, side1) ?? FindFaceOnSide(point, host, side2);
        }

        private Reference FindNearestReference(XYZ point, XYZ direction)
        {
            return FindHits(point, direction).FirstOrDefault();
        }

        /// <summary>Every wall and column face on the ray, nearest first, without the ignored (round and steel) columns.</summary>
        private List<Reference> FindHits(XYZ point, XYZ direction)
        {
            return _intersector.Find(point, direction)
                .Select(hit => hit.GetReference())
                .Where(reference => !IsIgnoredColumn(reference))
                .OrderBy(reference => point.DistanceTo(reference.GlobalPoint))
                .ToList();
        }

        private HostFace FindFaceOnSide(XYZ point, HostTarget host, XYZ side)
        {
            List<Reference> hits = FindHits(point, side);
            Reference face = hits.FirstOrDefault(host.Matches);
            if (face == null) return null;
            bool onColumn = host.IsColumn;

            // A column in front of the host face (more than flush with it) carries the support.
            double hostDistance = point.DistanceTo(face.GlobalPoint);
            Reference column = hits.FirstOrDefault(hit => !host.Matches(hit) && IsColumn(hit)
                && point.DistanceTo(hit.GlobalPoint) < hostDistance - CantileverConstants.ColumnFlushTolerance);
            if (column != null)
            {
                face = column;
                onColumn = true;
            }

            // The family is placed with its reference direction along the face (old add-in: the ray turned back by 90 degrees).
            XYZ referenceDirection = new XYZ(side.Y, -side.X, 0.0);
            return new HostFace(face, face.GlobalPoint, referenceDirection, onColumn);
        }

        /// <summary>Horizontal unit direction of the wall at the point, in project coordinates. Curved walls: the tangent nearest to the point.</summary>
        private XYZ GetWallDirection(HostTarget target, XYZ point)
        {
            Transform toHost;
            Wall wall = Resolve(target, out toHost) as Wall;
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

            return Flat(toHost.OfVector(tangent));
        }

        /// <summary>
        /// Horizontal direction of the column face that looks at the point, in project coordinates: of the column's two axes (hand and
        /// facing), the one pointing more towards the point is the face normal; the face runs square to it.
        /// </summary>
        private XYZ GetColumnFaceDirection(HostTarget target, XYZ point)
        {
            Transform toHost;
            FamilyInstance column = Resolve(target, out toHost) as FamilyInstance;
            LocationPoint location = column == null ? null : column.Location as LocationPoint;
            if (location == null) return null;

            XYZ hand = Flat(toHost.OfVector(column.HandOrientation));
            XYZ facing = Flat(toHost.OfVector(column.FacingOrientation));
            XYZ toPoint = Flat(point - toHost.OfPoint(location.Point));
            if (hand == null || facing == null) return null;
            if (toPoint == null) return hand;

            XYZ normal = System.Math.Abs(hand.DotProduct(toPoint)) >= System.Math.Abs(facing.DotProduct(toPoint)) ? hand : facing;
            return new XYZ(normal.Y, -normal.X, 0.0);
        }

        private static XYZ Flat(XYZ vector)
        {
            XYZ flat = new XYZ(vector.X, vector.Y, 0.0);
            return flat.GetLength() < CantileverConstants.VerticalTolerance ? null : flat.Normalize();
        }

        private Element Resolve(HostTarget target, out Transform toHost)
        {
            toHost = Transform.Identity;
            if (!target.IsLinked) return _document.GetElement(target.ElementId);

            RevitLinkInstance link = _document.GetElement(target.LinkInstanceId) as RevitLinkInstance;
            Document linkedDocument = link == null ? null : link.GetLinkDocument();
            if (linkedDocument == null) return null;

            toHost = link.GetTotalTransform();
            return linkedDocument.GetElement(target.ElementId);
        }

        /// <summary>The element a ray hit, in the project or in a link.</summary>
        private Element HitElement(Reference reference, out RevitLinkInstance link)
        {
            Element element = _document.GetElement(reference.ElementId);
            link = element as RevitLinkInstance;
            if (link == null) return element;

            Document linkedDocument = link.GetLinkDocument();
            return linkedDocument == null ? null : linkedDocument.GetElement(reference.LinkedElementId);
        }

        private static bool IsColumnElement(Element element)
        {
            if (element == null || element.Category == null) return false;
            ElementId category = element.Category.Id;
            return category.Equals(StructuralColumnsId) || category.Equals(ColumnsId);
        }

        /// <summary>
        /// A round column (a vertical cylindrical face) or a steel one (structural material Steel): ignored, its faces are not usable
        /// for a support.
        /// </summary>
        private bool IsIgnoredColumn(Reference reference)
        {
            RevitLinkInstance link;
            Element element = HitElement(reference, out link);
            if (!IsColumnElement(element)) return false;

            string key = (link == null ? "-" : link.Id.ToString()) + "/" + element.Id;
            bool ignored;
            if (_ignoredColumns.TryGetValue(key, out ignored)) return ignored;

            FamilyInstance instance = element as FamilyInstance;
            ignored = (instance != null && instance.StructuralMaterialType == Autodesk.Revit.DB.Structure.StructuralMaterialType.Steel) || HasRoundSide(element);
            _ignoredColumns[key] = ignored;
            return ignored;
        }

        private static bool HasRoundSide(Element element)
        {
            GeometryElement geometry = element.get_Geometry(new Options());
            return geometry != null && HasRoundSide(geometry);
        }

        private static bool HasRoundSide(GeometryElement geometry)
        {
            foreach (GeometryObject item in geometry)
            {
                GeometryInstance instance = item as GeometryInstance;
                if (instance != null)
                {
                    GeometryElement inner = instance.GetInstanceGeometry();
                    if (inner != null && HasRoundSide(inner)) return true;
                    continue;
                }

                Solid solid = item as Solid;
                if (solid == null || solid.Faces.IsEmpty) continue;
                foreach (Face face in solid.Faces)
                {
                    CylindricalFace cylinder = face as CylindricalFace;
                    if (cylinder != null && System.Math.Abs(cylinder.Axis.Normalize().Z) > 0.99) return true;
                }
            }
            return false;
        }

        private bool IsColumn(Reference reference)
        {
            RevitLinkInstance link;
            return IsColumnElement(HitElement(reference, out link));
        }

        /// <summary>The wall or column a ray hit, in the project or in a link (the old add-in failed on walls of the project itself).</summary>
        private HostTarget ToHostTarget(Reference reference)
        {
            RevitLinkInstance link;
            Element element = HitElement(reference, out link);
            bool isColumn = IsColumnElement(element);
            if (element == null || (!isColumn && !(element is Wall))) return null;

            ElementId linkId = link == null ? ElementId.InvalidElementId : link.Id;
            return new HostTarget(linkId, element.Id, isColumn);
        }
    }
}
