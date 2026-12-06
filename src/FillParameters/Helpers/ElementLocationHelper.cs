using Autodesk.Revit.DB;

namespace FillParameters.Helpers
{
    internal static class ElementLocationHelper
    {
        /// <summary>
        /// The point used to decide which room an element is in: the insertion point of point-based families,
        /// the middle of curve-based elements, otherwise the centre of the bounding box.
        /// </summary>
        public static bool TryGetReferencePoint(Element element, out XYZ point)
        {
            Location location = element.Location;

            LocationPoint locationPoint = location as LocationPoint;
            if (locationPoint != null)
            {
                point = locationPoint.Point;
                return true;
            }

            LocationCurve locationCurve = location as LocationCurve;
            if (locationCurve != null && locationCurve.Curve != null)
            {
                point = locationCurve.Curve.Evaluate(0.5, true);
                return true;
            }

            BoundingBoxXYZ box = element.get_BoundingBox(null);
            if (box != null)
            {
                point = (box.Min + box.Max) / 2.0;
                return true;
            }

            point = null;
            return false;
        }
    }
}
