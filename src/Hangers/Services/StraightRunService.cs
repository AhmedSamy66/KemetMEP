using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Hangers.Helpers;
using Hangers.Models;

namespace Hangers.Services
{
    /// <summary>
    /// Groups the elements to support into straight runs (Models.StraightRun) by following their connectors: element to element, or
    /// through a fitting or an inline accessory to the element on its other side, as long as both are on the same straight line.
    /// A bend, a branch going off sideways, an offset or an element that is not being supported ends the run.
    /// Double pipes are not grouped: a support there belongs to a pair of pipes, and the pairs are found element by element.
    /// </summary>
    internal sealed class StraightRunService
    {
        /// <summary>How far the next element's axis may be from the line (eccentric reducers end the run).</summary>
        private const double OnLineTolerance = 0.01;

        private static readonly BuiltInCategory[] PassThroughCategories =
        {
            BuiltInCategory.OST_PipeFitting, BuiltInCategory.OST_DuctFitting, BuiltInCategory.OST_CableTrayFitting,
            BuiltInCategory.OST_PipeAccessory, BuiltInCategory.OST_DuctAccessory
        };

        private readonly SupportRunContext _context;

        public StraightRunService(SupportRunContext context)
        {
            _context = context;
        }

        public List<StraightRun> BuildRuns(IList<SupportTarget> targets)
        {
            if (_context.Settings.Category == SupportCategory.DoublePipe)
                return targets.Select(target => new StraightRun(new[] { target })).ToList();

            Dictionary<int, int> indexById = new Dictionary<int, int>();
            for (int i = 0; i < targets.Count; i++) indexById[targets[i].SourceElementId] = i;

            int[] parent = Enumerable.Range(0, targets.Count).ToArray();
            for (int i = 0; i < targets.Count; i++)
            {
                foreach (int neighbourId in FindConnectedElementIds(targets[i].Curve))
                {
                    int j;
                    if (!indexById.TryGetValue(neighbourId, out j) || j == i) continue;
                    if (!AreOnOneLine(targets[i], targets[j])) continue;
                    parent[Find(parent, i)] = Find(parent, j);
                }
            }

            return Enumerable.Range(0, targets.Count)
                .GroupBy(i => Find(parent, i))
                .Select(group => new StraightRun(group.Select(i => targets[i]).ToList()))
                .ToList();
        }

        private static int Find(int[] parent, int i)
        {
            while (parent[i] != i)
            {
                parent[i] = parent[parent[i]];
                i = parent[i];
            }
            return i;
        }

        private static bool AreOnOneLine(SupportTarget a, SupportTarget b)
        {
            if (System.Math.Abs(a.Direction.DotProduct(b.Direction)) < SupportConstants.ParallelCosine) return false;
            Line line = Line.CreateUnbound(a.CenterLine.GetEndPoint(0), a.Direction);
            return line.Distance(b.CenterLine.GetEndPoint(0)) <= OnLineTolerance
                && line.Distance(b.CenterLine.GetEndPoint(1)) <= OnLineTolerance;
        }

        /// <summary>Elements joined to this one directly or through one fitting / inline accessory (ids in the source document).</summary>
        private static IEnumerable<int> FindConnectedElementIds(MEPCurve curve)
        {
            List<int> ids = new List<int>();
            foreach (Connector own in EndConnectors(curve.ConnectorManager))
            {
                foreach (Connector other in ConnectedTo(own))
                {
                    Element owner = other.Owner;
                    if (owner == null || owner.Id.Equals(curve.Id)) continue;

                    if (owner is MEPCurve)
                    {
                        ids.Add(owner.Id.ToInt());
                        continue;
                    }

                    FamilyInstance fitting = owner as FamilyInstance;
                    if (fitting == null || fitting.MEPModel == null || fitting.MEPModel.ConnectorManager == null) continue;
                    if (!IsPassThrough(fitting)) continue;

                    foreach (Connector exit in EndConnectors(fitting.MEPModel.ConnectorManager))
                    {
                        if (exit.Id == other.Id) continue;
                        foreach (Connector next in ConnectedTo(exit))
                        {
                            MEPCurve nextCurve = next.Owner as MEPCurve;
                            if (nextCurve != null && !nextCurve.Id.Equals(curve.Id)) ids.Add(nextCurve.Id.ToInt());
                        }
                    }
                }
            }
            return ids;
        }

        private static bool IsPassThrough(Element element)
        {
            if (element.Category == null) return false;
            return PassThroughCategories.Any(category => element.Category.Id.Equals(new ElementId(category)));
        }

        private static IEnumerable<Connector> EndConnectors(ConnectorManager manager)
        {
            if (manager == null) yield break;
            foreach (Connector connector in manager.Connectors)
            {
                if (connector.ConnectorType == ConnectorType.End) yield return connector;
            }
        }

        private static IEnumerable<Connector> ConnectedTo(Connector connector)
        {
            if (!connector.IsConnected) yield break;
            foreach (Connector other in connector.AllRefs)
            {
                if (other.ConnectorType != ConnectorType.Logical) yield return other;
            }
        }
    }
}
