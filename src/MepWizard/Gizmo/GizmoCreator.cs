using System;
using Autodesk.Revit.DB;
using MepWizard.Config;
using MepWizard.Core;

namespace MepWizard.Gizmo
{
    internal static class GizmoCreator
    {
        /// <summary>
        /// Creates a new element (same family and size as the source) from the connector, in the direction of the
        /// chosen tick and with the chosen length, and joins it with an elbow.
        /// message = null means everything went fine. If only the elbow fails the element stays and the message
        /// explains why.
        /// </summary>
        public static ElementId Create(Document doc, GizmoHit hit, double lengthFt, out string message)
        {
            message = null;
            try
            {
                MEPCurve src = doc.GetElement(hit.CurveId) as MEPCurve;
                if (src == null) { message = "The source element no longer exists."; return null; }

                MepKind kind = hit.Kind;
                XYZ start = hit.Origin;
                XYZ end = start + hit.Direction * lengthFt;

                CurveBlueprint bp = MepElements.Prepare(doc, src, kind, out message);
                if (bp == null) return null;

                using (var t = new Transaction(doc, "MEP Wizard: Add " + kind + " + Elbow"))
                {
                    t.Start();

                    MEPCurve np = MepElements.Create(doc, bp, start, end);
                    doc.Regenerate();

                    Connector a = MepElements.Nearest(src, start);

                    // Rectangular elements: rotate the new element around its axis so width / height match the source
                    try
                    {
                        if (MepElements.AlignOrientation(doc, np, a, hit.Direction, start)) doc.Regenerate();
                    }
                    catch (Exception ex)
                    {
                        message = "Could not match the cross-section orientation: " + ex.Message;
                    }

                    // The elbow runs in a SubTransaction: if it fails only the elbow is rolled back, the element stays
                    Connector b = MepElements.Nearest(np, start);
                    if (a != null && b != null && !a.IsConnected && !b.IsConnected)
                    {
                        using (var st = new SubTransaction(doc))
                        {
                            st.Start();
                            try
                            {
                                doc.Create.NewElbowFitting(a, b);
                                st.Commit();
                            }
                            catch (Exception ex)
                            {
                                st.RollBack();
                                double ang = Math.Acos(Math.Max(-1, Math.Min(1, hit.Direction.DotProduct(hit.Handle.Axis)))) * 180.0 / Math.PI;
                                double gapMm = a.Origin.DistanceTo(b.Origin) * 304.8;
                                string rules = MepElements.DescribeRouting(doc, src, RoutingPreferenceRuleGroupType.Elbows);
                                message = (message == null ? "" : message + "\n") +
                                          "The " + kind + " was created but the elbow failed (deviation angle " +
                                          ang.ToString("F0") + " deg, connector gap " + gapMm.ToString("0.###") + " mm):\n" +
                                          ex.Message +
                                          (rules != null ? "\n\nElbow fittings in the routing preferences:\n" + rules : "");
                            }
                        }
                    }

                    return MepElements.TryCommit(t, ref message) ? np.Id : null;
                }
            }
            catch (Exception ex)
            {
                message = ex.Message;
                return null;
            }
        }
    }
}
