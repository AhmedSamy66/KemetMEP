using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.DB.Plumbing;
using MepWizard.Config;
using MepWizard.Core;

namespace MepWizard.Branch
{
    internal static class BranchCreator
    {
        /// <summary>
        /// Creates a new element (same family and size as the source) from the gizmo point on the element axis, with
        /// the given length in the direction of the chosen spoke, and connects it:
        /// - Pipe: Tee (splits the original pipe at the point with PlumbingUtils.BreakCurve + NewTeeFitting).
        ///   If the branch is not perpendicular (+-0.1 deg) to the pipe (a 45 deg wye, say): NewTeeFitting only accepts
        ///   up to 1 deg of deviation, so a tee with a temporary perpendicular branch is made, the branch is deleted,
        ///   the tee's Connector.Angle is changed, and the real branch is drawn and connected (CreateAngledPipeBranch).
        /// - Duct: takeoff, falling back to a tee (MechanicalUtils.BreakCurve + NewTeeFitting).
        /// - CableTray: tee (manual split: copy of the tray + edited curves + reconnected neighbours + NewTeeFitting).
        /// If the connection fails it is rolled back (SubTransaction); the new element stays and the message explains why.
        /// message = null means everything went fine.
        /// </summary>
        public static ElementId Create(Document doc, BranchHit hit, double lengthFt, out string message)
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

                // sizes chosen in the size bar (null = same size as the source). They apply to every element made below.
                bp.SizeOverrides = hit.Handle.ChosenSizes();

                using (var t = new Transaction(doc, "MEP Wizard: Branch " + kind))
                {
                    t.Start();

                    MEPCurve np = null;
                    string angledErr = null;

                    // Pipe at an angle other than 90 deg: the known workaround = perpendicular tee + change Connector.Angle
                    if (kind == MepKind.Pipe && NeedsAngledTee(src, hit.Direction))
                    {
                        // The angled tee is built with the source size (the way that is known to work); the size chosen on
                        // the wheel is applied to the new pipe at the end and Revit resizes the tee branch with it.
                        List<KeyValuePair<BuiltInParameter, double>> chosen = bp.SizeOverrides;
                        bp.SizeOverrides = null;

                        np = CreateAngledPipeBranch(doc, bp, start, hit.Direction, lengthFt, out angledErr);
                        if (np != null)
                        {
                            if (chosen != null)
                            {
                                string sizeErr = ApplySizes(doc, np, chosen);
                                if (sizeErr != null)
                                    message = "The branch was created with the pipe's own size, because Revit could not apply " +
                                              "the chosen size:\n" + sizeErr;
                            }
                            return MepElements.TryCommit(t, ref message) ? np.Id : null;
                        }

                        // failed: continue the normal way (works up to 1 deg from perpendicular) with the chosen size from the
                        // start, and report why in the message
                        bp.SizeOverrides = chosen;
                    }

                    np = MepElements.Create(doc, bp, start, end);
                    doc.Regenerate();

                    // Rectangular / oval ducts and cable trays: Revit gives the new element its own default rotation about the
                    // axis (arbitrary for a vertical branch). Turn it so its width stays parallel to the main's width,
                    // like the main's cross section carried along to the branch direction (round elements are skipped).
                    if (kind == MepKind.Duct || kind == MepKind.CableTray)
                    {
                        try
                        {
                            Connector mainConn = MepElements.Nearest(src, start);
                            if (mainConn != null && MepElements.AlignOrientation(doc, np, mainConn, hit.Direction, start))
                                doc.Regenerate();
                        }
                        catch (Exception ex)
                        {
                            message = "Could not match the cross-section orientation: " + ex.Message;
                        }
                    }

                    string fitErr = null;
                    bool done;
                    if (kind == MepKind.Duct)
                    {
                        // ducts: takeoff first, tee as the fallback
                        string e1, e2 = null;
                        done = TryTakeoff(doc, src, np, start, out e1);
                        if (!done) done = TryTee(doc, src, np, start, kind, out e2);
                        if (!done) fitErr = "Takeoff: " + e1 + "\nTee: " + e2;
                    }
                    else
                    {
                        // Pipe / CableTray: tee
                        done = TryTee(doc, src, np, start, kind, out fitErr);
                    }
                    if (!done)
                        message = "The " + kind + " was created but the connection failed:\n" + fitErr +
                                  (angledErr != null ? "\n\nAngled tee (Connector.Angle):\n" + angledErr : "");

                    return MepElements.TryCommit(t, ref message) ? np.Id : null;
                }
            }
            catch (Exception ex)
            {
                message = ex.Message;
                return null;
            }
        }

        // ------------------------------------------------------------ angled tee (wye)
        /// <summary>The branch is not perpendicular to the pipe (more than 0.1 deg away from 90 deg).</summary>
        private static bool NeedsAngledTee(MEPCurve src, XYZ dir)
        {
            var line = (src.Location as LocationCurve)?.Curve as Line;
            if (line == null) return false;
            double ang = line.Direction.Normalize().AngleTo(dir) * 180.0 / Math.PI;
            return Math.Abs(ang - 90.0) > 0.1;
        }

        /// <summary>
        /// Steps (same fix as the Revit API forum thread "Fitting cannot be created because the angle between them is
        /// too small or too large"):
        /// 1) a temporary stub perpendicular to the pipe, inside the plane (axis, real branch direction).
        /// 2) split the pipe + NewTeeFitting (perpendicular = succeeds).
        /// 3) delete the stub, leaving the tee with a free connector.
        /// 4) set that connector's Connector.Angle to the wanted angle and verify its real direction.
        /// 5) draw the real branch from the connector and connect it.
        /// Both orders of the run connectors are tried (the side the wye leans towards), each in a SubTransaction.
        /// </summary>
        private static MEPCurve CreateAngledPipeBranch(Document doc, CurveBlueprint bp, XYZ p, XYZ dir,
                                                       double lengthFt, out string error)
        {
            error = null;
            var src = (Pipe)bp.Source;
            var line = (src.Location as LocationCurve)?.Curve as Line;
            if (line == null) { error = "Only straight pipes are supported."; return null; }
            XYZ axis = line.Direction.Normalize();

            // the stub is perpendicular to the axis inside the plane of the real branch (this sets the lean direction)
            XYZ perp = dir - axis * dir.DotProduct(axis);
            if (perp.GetLength() < 1e-6) { error = "The branch is parallel to the pipe."; return null; }
            perp = perp.Normalize();

            double acute = axis.AngleTo(dir);                         // angle with the leaning side
            if (acute > Math.PI / 2) acute = Math.PI - acute;
            double delta = Math.PI / 2 - acute;                       // deviation from perpendicular

            double stubLen = Math.Max(2.0, src.Diameter * 4.0);       // feet
            double minLen = WizardConfig.General.MinLengthMm / 304.8;
            double tol = 1.0 * Math.PI / 180.0;                       // branch direction tolerance after changing the angle

            var errors = new List<string>();
            for (int order = 0; order < 2; order++)
            {
                using (var st = new SubTransaction(doc))
                {
                    st.Start();
                    try
                    {
                        // 1) perpendicular stub
                        MEPCurve stub = MepElements.Create(doc, bp, p, p + perp * stubLen);
                        doc.Regenerate();

                        // 2) split + tee
                        MEPCurve second = doc.GetElement(PlumbingUtils.BreakCurve(doc, src.Id, p)) as MEPCurve;
                        if (second == null) throw new InvalidOperationException("Could not split the original pipe.");
                        doc.Regenerate();

                        Connector r1 = MepElements.Nearest(src, p), r2 = MepElements.Nearest(second, p), sc = MepElements.Nearest(stub, p);
                        if (r1 == null || r2 == null || sc == null)
                            throw new InvalidOperationException("Connectors not found at the split point.");

                        FamilyInstance tee = order == 0
                            ? doc.Create.NewTeeFitting(r1, r2, sc)
                            : doc.Create.NewTeeFitting(r2, r1, sc);

                        // 3) delete the stub
                        doc.Delete(stub.Id);
                        doc.Regenerate();

                        Connector bc = FreeConnector(tee);
                        if (bc == null)
                            throw new InvalidOperationException("The tee has no free branch connector." + DescribeConnectors(tee));

                        // 4) Connector.Angle: try the likely values and verify the real direction
                        double a0 = 0.0;
                        try { a0 = bc.Angle; } catch { }
                        double[] candidates = { acute, Math.PI - acute, a0 - delta, a0 + delta };

                        bool ok = false;
                        var tried = new List<double>();
                        foreach (double cand in candidates)
                        {
                            bool dup = false;
                            foreach (double t0 in tried) if (Math.Abs(t0 - cand) < 1e-6) dup = true;
                            if (dup) continue;
                            tried.Add(cand);

                            try
                            {
                                bc.Angle = cand;
                                doc.Regenerate();
                            }
                            catch (Exception exA)
                            {
                                errors.Add("order " + order + ", Angle=" +
                                           (cand * 180.0 / Math.PI).ToString("F2", CultureInfo.InvariantCulture) + ": " + exA.Message);
                                continue;
                            }

                            bc = FreeConnector(tee) ?? bc;
                            if (bc.CoordinateSystem.BasisZ.AngleTo(dir) < tol) { ok = true; break; }
                        }
                        if (!ok)
                            throw new InvalidOperationException("Could not get the branch connector to point in the wanted direction.");

                        // 5) the real branch from the connector (length measured from the gizmo point)
                        XYZ s = bc.Origin;
                        XYZ outDir = bc.CoordinateSystem.BasisZ;
                        double rem = Math.Max(lengthFt - s.DistanceTo(p), minLen);

                        MEPCurve np = MepElements.Create(doc, bp, s, s + outDir * rem);
                        doc.Regenerate();

                        Connector pc = MepElements.Nearest(np, s);
                        if (pc != null && !pc.IsConnectedTo(bc)) pc.ConnectTo(bc);

                        st.Commit();
                        return np;
                    }
                    catch (Exception ex)
                    {
                        st.RollBack();
                        errors.Add("order " + order + ": " + ex.Message);
                    }
                }
            }

            error = string.Join("\n", errors);
            return null;
        }

        /// <summary>Sets the chosen sizes on an element that is already connected (the tee follows). Null = done, otherwise why not.</summary>
        private static string ApplySizes(Document doc, MEPCurve curve, List<KeyValuePair<BuiltInParameter, double>> sizes)
        {
            using (var st = new SubTransaction(doc))
            {
                st.Start();
                try
                {
                    MepElements.ApplySizes(curve, sizes);
                    doc.Regenerate();
                    st.Commit();
                    return null;
                }
                catch (Exception ex)
                {
                    st.RollBack();
                    return ex.Message;
                }
            }
        }

        /// <summary>What every connector of a fitting is connected to (for error messages).</summary>
        private static string DescribeConnectors(FamilyInstance fi)
        {
            try
            {
                var parts = new List<string>();
                foreach (Connector c in fi.MEPModel.ConnectorManager.Connectors)
                {
                    string to = "free";
                    if (c.IsConnected)
                    {
                        var owners = new List<string>();
                        foreach (Connector r in c.AllRefs)
                        {
                            if (r.Owner == null || r.Owner.Id == fi.Id) continue;
                            string kind = r.Owner.Category != null ? r.Owner.Category.Name : r.Owner.GetType().Name;
                            owners.Add(kind + " " + r.Owner.Id);
                        }
                        to = owners.Count > 0 ? string.Join(" / ", owners) : "connected";
                    }
                    parts.Add("#" + c.Id + " -> " + to);
                }
                return " (connectors: " + string.Join("; ", parts) + ")";
            }
            catch { return ""; }
        }

        /// <summary>First free connector of the fitting (the tee branch once the stub is deleted).</summary>
        private static Connector FreeConnector(FamilyInstance fi)
        {
            if (fi == null || fi.MEPModel == null || fi.MEPModel.ConnectorManager == null) return null;
            foreach (Connector c in fi.MEPModel.ConnectorManager.Connectors)
                if (!c.IsConnected) return c;
            return null;
        }

        // ------------------------------------------------------------ connection
        private static bool TryTakeoff(Document doc, MEPCurve src, MEPCurve np, XYZ p, out string error)
        {
            error = null;
            Connector b = MepElements.Nearest(np, p);
            if (b == null || b.IsConnected) { error = "no free connector on the new element."; return false; }

            using (var st = new SubTransaction(doc))
            {
                st.Start();
                try
                {
                    doc.Create.NewTakeoffFitting(b, src);
                    st.Commit();
                    return true;
                }
                catch (Exception ex) { st.RollBack(); error = ex.Message; return false; }
            }
        }

        /// <summary>
        /// Splits the original element at p and joins both halves and the branch with a tee.
        /// NewTeeFitting(run1, run2, branch): the first two are the run (the halves), the third is the branch.
        /// All inside a SubTransaction: if anything fails the split is rolled back too.
        /// </summary>
        private static bool TryTee(Document doc, MEPCurve src, MEPCurve np, XYZ p, MepKind kind, out string error)
        {
            error = null;
            using (var st = new SubTransaction(doc))
            {
                st.Start();
                try
                {
                    MEPCurve second = SplitAt(doc, src, p, kind);
                    if (second == null) throw new InvalidOperationException("Could not split the original element.");
                    doc.Regenerate();

                    Connector run1 = MepElements.Nearest(src, p);      // end of the first half at p
                    Connector run2 = MepElements.Nearest(second, p);   // start of the second half at p
                    Connector branch = MepElements.Nearest(np, p);     // start of the new element
                    if (run1 == null || run2 == null || branch == null)
                        throw new InvalidOperationException("Connectors not found at the split point.");

                    CreateTee(doc, src, run1, run2, branch);
                    st.Commit();
                    return true;
                }
                catch (Exception ex) { st.RollBack(); error = ex.Message; return false; }
            }
        }

        /// <summary>Returns the second half after the split (both halves end at p).</summary>
        private static MEPCurve SplitAt(Document doc, MEPCurve src, XYZ p, MepKind kind)
        {
            if (kind == MepKind.Pipe)
                return doc.GetElement(PlumbingUtils.BreakCurve(doc, src.Id, p)) as MEPCurve;
            if (kind == MepKind.Duct)
                return doc.GetElement(MechanicalUtils.BreakCurve(doc, src.Id, p)) as MEPCurve;
            return SplitManually(doc, src, p);   // CableTray
        }

        /// <summary>
        /// Manual split (cable tray): a copy of the element in place (keeps size, rotation and all parameters);
        /// the original becomes a->p, the copy p->b, and neighbours that were connected at b move to the copy.
        /// </summary>
        private static MEPCurve SplitManually(Document doc, MEPCurve src, XYZ p)
        {
            var lc = src.Location as LocationCurve;
            var line = lc == null ? null : lc.Curve as Line;
            if (line == null) throw new InvalidOperationException("Only straight elements can be split.");

            XYZ a = line.GetEndPoint(0), b = line.GetEndPoint(1);
            if (p.DistanceTo(a) < 1e-3 || p.DistanceTo(b) < 1e-3)
                throw new InvalidOperationException("The point is at the end of the element.");

            // what is connected at end b
            Connector srcB = MepElements.Nearest(src, b);
            var neighbours = new List<Connector>();
            if (srcB != null)
                foreach (Connector r in srcB.AllRefs)
                    if (r.Owner != null && r.Owner.Id != src.Id) neighbours.Add(r);

            ICollection<ElementId> copied = ElementTransformUtils.CopyElement(doc, src.Id, XYZ.Zero);
            MEPCurve copy = null;
            foreach (ElementId id in copied) { copy = doc.GetElement(id) as MEPCurve; if (copy != null) break; }
            if (copy == null) throw new InvalidOperationException("Could not copy the original element.");

            foreach (Connector r in neighbours) srcB.DisconnectFrom(r);

            lc.Curve = Line.CreateBound(a, p);
            ((LocationCurve)copy.Location).Curve = Line.CreateBound(p, b);
            doc.Regenerate();

            Connector copyB = MepElements.Nearest(copy, b);
            if (copyB != null)
                foreach (Connector r in neighbours) copyB.ConnectTo(r);

            return copy;
        }

        /// <summary>
        /// NewTeeFitting in both orders: the half the branch leans towards can be the first or the second depending on
        /// how the pipe was drawn. Revit itself picks the fitting (tee or wye) from Routing Preferences -> Junctions
        /// according to the angle. If both fail the message lists the real angles and the junction fittings of the type.
        /// </summary>
        private static void CreateTee(Document doc, MEPCurve src, Connector run1, Connector run2, Connector branch)
        {
            try { doc.Create.NewTeeFitting(run1, run2, branch); return; }
            catch (Exception ex1)
            {
                try { doc.Create.NewTeeFitting(run2, run1, branch); return; }
                catch (Exception) { /* fall through to the message */ }

                string msg = ex1.Message +
                    "\n\nBranch angle to each side of the run: " + AngleDeg(branch, run1) + " / " + AngleDeg(branch, run2) + " deg";
                string rules = MepElements.DescribeRouting(doc, src, RoutingPreferenceRuleGroupType.Junctions);
                if (rules != null)
                    msg += "\n\nJunction fittings in the routing preferences:\n" + rules;
                throw new InvalidOperationException(msg);
            }
        }

        /// <summary>Angle between the outward directions of two connectors (degrees).</summary>
        private static string AngleDeg(Connector a, Connector b)
        {
            double ang = a.CoordinateSystem.BasisZ.AngleTo(b.CoordinateSystem.BasisZ) * 180.0 / Math.PI;
            return ang.ToString("F3", CultureInfo.InvariantCulture);
        }
    }
}
