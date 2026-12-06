using System;
using Autodesk.Revit.DB;

namespace MepWizard.Core
{
    /// <summary>
    /// The cross-section frame shared by the Gizmo and Branch tools: V = world Z projected on the cross section,
    /// U horizontal. For a vertical element there is no horizontal direction to take from the element itself, so the
    /// horizontal reference comes from the nearest non-vertical element of the same run (instead of the world X / Y axes).
    /// Works for every family (pipes, ducts, conduits, cable trays).
    /// </summary>
    internal static class MepFrames
    {
        /// <summary>|axis.Z| above this counts as vertical.</summary>
        private const double VerticalZ = 0.999;

        /// <summary>
        /// Frame in the cross-section plane of an element whose (outward) axis direction is <paramref name="w"/>.
        /// <paramref name="curve"/> is the element the search for a horizontal reference starts from.
        /// </summary>
        public static void CrossSection(MEPCurve curve, XYZ w, out XYZ u, out XYZ v)
        {
            bool vertical = Math.Abs(w.Z) > VerticalZ;

            if (vertical)
            {
                XYZ reference = FindHorizontalReference(curve);
                if (reference != null)
                {
                    // exactly perpendicular to w (w can be a degree or two off vertical)
                    XYZ pu = reference - w * reference.DotProduct(w);
                    if (pu.GetLength() > 1e-6)
                    {
                        u = pu.Normalize();
                        v = w.CrossProduct(u).Normalize();
                        return;
                    }
                }
            }

            // no reference found (or the element is not vertical): the world axes, as before
            XYZ upRef = vertical ? XYZ.BasisY : XYZ.BasisZ;
            u = upRef.CrossProduct(w).Normalize();
            v = w.CrossProduct(u).Normalize();
        }

        /// <summary>
        /// The horizontal direction of the nearest non-vertical straight element along the run. Vertical neighbours are
        /// skipped, so the search goes further back. Null when nothing usable is found.
        /// </summary>
        private static XYZ FindHorizontalReference(MEPCurve start)
        {
            MEPCurve found = RunSearch.FindAlong(start, c => Math.Abs(RunSearch.LineOf(c).Direction.Z) <= VerticalZ, false);
            if (found == null) return null;

            XYZ d = RunSearch.LineOf(found).Direction;
            return new XYZ(d.X, d.Y, 0).Normalize();
        }
    }
}
