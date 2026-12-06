using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;

namespace MepWizard.Core
{
    /// <summary>
    /// Walks along a run of connected elements (through fittings), nearest first, looking for the first straight element
    /// that satisfies a condition. Shared by the frame reference (<see cref="MepFrames"/>) and the drain slope inheritance.
    /// </summary>
    internal static class RunSearch
    {
        /// <summary>Upper limit of elements visited, so a huge model can never make this slow.</summary>
        private const int MaxElements = 40;

        private sealed class Step
        {
            public Element Element;
            public Connector Entry;   // connector of Element that was used to get here (null for the start element)
        }

        /// <summary>The straight line of an element, or null (flex / curved elements have none).</summary>
        public static Line LineOf(MEPCurve curve)
        {
            var lc = curve.Location as LocationCurve;
            return lc == null ? null : lc.Curve as Line;
        }

        /// <summary>
        /// The first straight element along the run for which <paramref name="accept"/> is true, starting at
        /// <paramref name="start"/> (itself first when <paramref name="includeStart"/>) and going both ways.
        /// Elements that do not satisfy the condition are passed through, so the search goes further along the run.
        /// Returns null when nothing is found.
        /// </summary>
        public static MEPCurve FindAlong(MEPCurve start, Func<MEPCurve, bool> accept, bool includeStart)
        {
            if (start == null) return null;
            if (includeStart && LineOf(start) != null && accept(start)) return start;

            var visited = new HashSet<ElementId> { start.Id };
            var queue = new Queue<Step>();
            queue.Enqueue(new Step { Element = start, Entry = null });

            int count = 0;
            while (queue.Count > 0 && count++ < MaxElements)
            {
                Step step = queue.Dequeue();

                foreach (Connector exit in ExitConnectors(step.Element, step.Entry))
                {
                    foreach (Connector other in exit.AllRefs)
                    {
                        Element next = other.Owner;
                        if (next == null || !visited.Add(next.Id)) continue;

                        MEPCurve curve = next as MEPCurve;
                        if (curve != null)
                        {
                            if (LineOf(curve) == null) continue;   // flex / curved element: cannot be judged, not followed
                            if (accept(curve)) return curve;
                            queue.Enqueue(new Step { Element = curve, Entry = other });
                        }
                        else if (next is FamilyInstance)
                        {
                            queue.Enqueue(new Step { Element = next, Entry = other });   // fitting / accessory: pass through
                        }
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// The connectors to continue through, "on the same line". Straight elements and 2-connector fittings (elbow,
        /// transition, valve ...) continue through their other end. A tee or cross entered on its run continues to the
        /// opposite run connector only (not into the branch); entered on the branch it continues to the others.
        /// </summary>
        private static List<Connector> ExitConnectors(Element element, Connector entry)
        {
            var result = new List<Connector>();

            ConnectorManager cm = null;
            MEPCurve curve = element as MEPCurve;
            FamilyInstance fi = element as FamilyInstance;
            if (curve != null) cm = curve.ConnectorManager;
            else if (fi != null && fi.MEPModel != null) cm = fi.MEPModel.ConnectorManager;
            if (cm == null) return result;

            var others = new List<Connector>();
            foreach (Connector c in cm.Connectors)
            {
                if (c.ConnectorType != ConnectorType.End) continue;
                if (entry != null && c.Id == entry.Id) continue;
                others.Add(c);
            }

            if (entry == null || curve != null || others.Count <= 1) return others;

            // fitting with 3 or more connectors: keep the ones that continue the line we came in on
            XYZ inDir = entry.CoordinateSystem.BasisZ;
            foreach (Connector c in others)
                if (c.CoordinateSystem.BasisZ.DotProduct(inDir) < -0.99) result.Add(c);

            return result.Count > 0 ? result : others;
        }
    }
}
