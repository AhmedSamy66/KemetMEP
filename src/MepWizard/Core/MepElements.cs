using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Electrical;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.DB.Plumbing;

namespace MepWizard.Core
{
    /// <summary>Element helpers shared by the Gizmo and Branch creators.</summary>
    internal static class MepElements
    {
        // Size parameters copied from the source element (the ones a family does not have are skipped).
        private static readonly BuiltInParameter[] SizeParams =
        {
            BuiltInParameter.RBS_PIPE_DIAMETER_PARAM,
            BuiltInParameter.RBS_CURVE_DIAMETER_PARAM,
            BuiltInParameter.RBS_CURVE_WIDTH_PARAM,
            BuiltInParameter.RBS_CURVE_HEIGHT_PARAM,
            BuiltInParameter.RBS_CONDUIT_DIAMETER_PARAM,
            BuiltInParameter.RBS_CABLETRAY_WIDTH_PARAM,
            BuiltInParameter.RBS_CABLETRAY_HEIGHT_PARAM,
        };

        /// <summary>The supported family of an element, or null (flex ducts / pipes and everything else are not supported).</summary>
        public static MepKind? KindOf(Element e)
        {
            if (e is Pipe) return MepKind.Pipe;
            if (e is Duct) return MepKind.Duct;
            if (e is Conduit) return MepKind.Conduit;
            if (e is CableTray) return MepKind.CableTray;
            return null;
        }

        /// <summary>Resolves type, system type and level for a new element. Returns null (with a message) on failure.</summary>
        public static CurveBlueprint Prepare(Document doc, MEPCurve src, MepKind kind, out string message)
        {
            message = null;

            ElementId sysId = ElementId.InvalidElementId;
            if (kind == MepKind.Pipe)
            {
                if (!ResolveSystemType(doc, src, BuiltInParameter.RBS_PIPING_SYSTEM_TYPE_PARAM,
                                       typeof(PipingSystemType), out sysId, out message)) return null;
            }
            else if (kind == MepKind.Duct)
            {
                if (!ResolveSystemType(doc, src, BuiltInParameter.RBS_DUCT_SYSTEM_TYPE_PARAM,
                                       typeof(MechanicalSystemType), out sysId, out message)) return null;
            }

            ElementId levelId = src.ReferenceLevel != null ? src.ReferenceLevel.Id : ElementId.InvalidElementId;
            if (levelId == ElementId.InvalidElementId)
            {
                Element lv = new FilteredElementCollector(doc).OfClass(typeof(Level)).FirstElement();
                if (lv == null) { message = "The project has no Level."; return null; }
                levelId = lv.Id;
            }

            return new CurveBlueprint
            {
                Source = src,
                Kind = kind,
                TypeId = src.GetTypeId(),
                SystemTypeId = sysId,
                LevelId = levelId
            };
        }

        /// <summary>Creates a straight element of the blueprint's family and copies the size of the source.</summary>
        public static MEPCurve Create(Document doc, CurveBlueprint bp, XYZ start, XYZ end)
        {
            MEPCurve np;
            switch (bp.Kind)
            {
                case MepKind.Pipe: np = Pipe.Create(doc, bp.SystemTypeId, bp.TypeId, bp.LevelId, start, end); break;
                case MepKind.Duct: np = Duct.Create(doc, bp.SystemTypeId, bp.TypeId, bp.LevelId, start, end); break;
                case MepKind.Conduit: np = Conduit.Create(doc, bp.TypeId, start, end, bp.LevelId); break;
                default: np = CableTray.Create(doc, bp.TypeId, start, end, bp.LevelId); break;
            }
            CopySize(bp.Source, np);

            ApplySizes(np, bp.SizeOverrides);
            return np;
        }

        /// <summary>
        /// Commits the transaction and checks the result: Commit() reports a failure through its return value (Revit can roll the
        /// change back when it cannot resolve an error), not through an exception. False = nothing was created; the reason is put in
        /// <paramref name="message"/> (in front of any message that was already there).
        /// </summary>
        public static bool TryCommit(Transaction transaction, ref string message)
        {
            if (transaction.Commit() == TransactionStatus.Committed) return true;

            message = "Revit rolled the change back, so nothing was created." + (message == null ? "" : "\n\n" + message);
            return false;
        }

        /// <summary>Sets the given size parameters on an element (the ones it does not have are skipped).</summary>
        public static void ApplySizes(MEPCurve curve, List<KeyValuePair<BuiltInParameter, double>> sizes)
        {
            if (sizes == null) return;
            foreach (KeyValuePair<BuiltInParameter, double> size in sizes)
            {
                Parameter p = curve.get_Parameter(size.Key);
                if (p == null || p.IsReadOnly || p.StorageType != StorageType.Double) continue;
                p.Set(size.Value);
            }
        }

        public static void CopySize(MEPCurve src, MEPCurve dst)
        {
            foreach (BuiltInParameter bip in SizeParams)
            {
                Parameter ps = src.get_Parameter(bip);
                Parameter pd = dst.get_Parameter(bip);
                if (ps == null || pd == null) continue;
                if (ps.StorageType != StorageType.Double || pd.StorageType != StorageType.Double) continue;
                if (pd.IsReadOnly || !ps.HasValue) continue;
                if (Math.Abs(pd.AsDouble() - ps.AsDouble()) < 1e-9) continue;
                pd.Set(ps.AsDouble());
            }
        }

        /// <summary>
        /// Rotates the new element around its axis so the connector's BasisX equals the source's BasisX after
        /// the same rotation that takes the source axis to the new direction (the cross-section frame is carried along, so the width of the
        /// new element stays parallel to the width of the source). Does nothing for round elements.
        /// </summary>
        public static bool AlignOrientation(Document doc, MEPCurve np, Connector srcConn, XYZ dir, XYZ start)
        {
            Connector nc = Nearest(np, start);
            if (nc == null || srcConn == null) return false;
            if (nc.Shape == ConnectorProfileType.Round) return false;

            XYZ w = srcConn.CoordinateSystem.BasisZ.Normalize();
            XYZ k = w.CrossProduct(dir);
            if (k.GetLength() < 1e-9) return false;
            k = k.Normalize();

            double theta = w.AngleTo(dir);
            XYZ desired = Transform.CreateRotation(k, theta).OfVector(srcConn.CoordinateSystem.BasisX);
            XYZ current = nc.CoordinateSystem.BasisX;

            double ang = current.AngleOnPlaneTo(desired, dir);       // 0..2pi
            if (ang > Math.PI) ang -= 2 * Math.PI;                    // -pi..pi
            // a rectangle is symmetric every 180 deg, so take the smaller turn
            if (ang > Math.PI / 2) ang -= Math.PI;
            else if (ang < -Math.PI / 2) ang += Math.PI;

            if (Math.Abs(ang) < 1e-6) return false;
            ElementTransformUtils.RotateElement(doc, np.Id, Line.CreateUnbound(start, dir), ang);
            return true;
        }

        /// <summary>The connector of the curve that is closest to the point.</summary>
        public static Connector Nearest(MEPCurve curve, XYZ p)
        {
            Connector best = null;
            double bestD = double.MaxValue;
            foreach (Connector c in curve.ConnectorManager.Connectors)
            {
                double d = c.Origin.DistanceTo(p);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }


        /// <summary>
        /// Fitting families of one routing-preference group (Elbows, Junctions, ...) of the element's type, for error
        /// messages. "(none)" means the type has no rule there, so Revit has nothing to place. Null for other families.
        /// </summary>
        public static string DescribeRouting(Document doc, MEPCurve src, RoutingPreferenceRuleGroupType group)
        {
            try
            {
                Element type = doc.GetElement(src.GetTypeId());
                RoutingPreferenceManager rpm = null;
                if (type is PipeType) rpm = ((PipeType)type).RoutingPreferenceManager;
                else if (type is DuctType) rpm = ((DuctType)type).RoutingPreferenceManager;
                if (rpm == null) return null;

                int n = rpm.GetNumberOfRules(group);
                var lines = new List<string> { "Type '" + type.Name + "':" };
                if (n == 0) lines.Add("(none)");
                for (int i = 0; i < n && i < 8; i++)
                {
                    RoutingPreferenceRule rule = rpm.GetRule(group, i);
                    var sym = doc.GetElement(rule.MEPPartId) as FamilySymbol;
                    lines.Add(sym != null ? sym.FamilyName + " : " + sym.Name : "(rule " + i + ": no fitting family loaded)");
                }
                return string.Join("\n", lines);
            }
            catch { return null; }
        }

        private static bool ResolveSystemType(Document doc, MEPCurve src, BuiltInParameter bip, Type fallbackClass,
                                              out ElementId id, out string message)
        {
            message = null;
            id = ElementId.InvalidElementId;
            Parameter p = src.get_Parameter(bip);
            if (p != null) id = p.AsElementId();
            if (id != null && id != ElementId.InvalidElementId) return true;

            Element any = new FilteredElementCollector(doc).OfClass(fallbackClass).FirstElement();
            if (any == null) { message = "The project has no system type of class " + fallbackClass.Name + "."; return false; }
            id = any.Id;
            return true;
        }
    }
}
