using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using SprinklersCounter.Helpers;
using SprinklersCounter.Models;
using KemetKit;

namespace SprinklersCounter.Services
{
    /// <summary>
    /// Counts the sprinklers that hang on a pipe network, starting at one end of a pipe and walking away from the pipe through its connectors:
    /// every branch, tee, cross, valve and flexible pipe is followed, so all sprinklers reachable in that direction are found.
    /// Read-only: it never changes the model.
    /// </summary>
    internal sealed class SprinklerCountService
    {
        private const string UnknownValueText = "unknown";

        /// <summary>Counts the sprinklers reachable from <paramref name="startPipe"/> through its <paramref name="direction"/> end.</summary>
        public SprinklerCountResult CountDownstream(MEPCurve startPipe, PipeEnd direction)
        {
            Connector startConnector = PipeNetworkHelper.GetEndConnector(startPipe, direction);
            if (startConnector == null)
            {
                throw new UserFacingException("The picked pipe has no connector at that end.");
            }

            var visited = new HashSet<ElementId> { startPipe.Id };
            var sprinklers = new List<FamilyInstance>();
            int networkElementCount = 0;

            // Connectors of the elements we are about to enter, each one is the door we come in through.
            var pending = new Stack<Connector>(PipeNetworkHelper.GetConnectedConnectors(startConnector));

            while (pending.Count > 0)
            {
                Connector entry = pending.Pop();
                Element owner = entry.Owner;

                // the start pipe is already in visited: a loop never sends the walk back through it
                if (!visited.Add(owner.Id)) continue;

                if (PipeNetworkHelper.IsSprinkler(owner))
                {
                    sprinklers.Add((FamilyInstance)owner);
                    continue;
                }

                if (!PipeNetworkHelper.IsPassThrough(owner)) continue;

                networkElementCount++;
                foreach (Connector exit in PipeNetworkHelper.GetPipingConnectors(owner))
                {
                    if (PipeNetworkHelper.IsSameConnector(exit, entry)) continue;

                    foreach (Connector next in PipeNetworkHelper.GetConnectedConnectors(exit))
                    {
                        pending.Push(next);
                    }
                }
            }

            return new SprinklerCountResult(
                DescribePipe(startPipe),
                sprinklers.Select(sprinkler => sprinkler.Id).ToList(),
                GroupByType(sprinklers),
                networkElementCount,
                DocumentIdentity.Of(startPipe.Document));
        }

        private static IList<SprinklerTypeCount> GroupByType(IEnumerable<FamilyInstance> sprinklers)
        {
            return sprinklers
                .GroupBy(sprinkler => GetTypeName(sprinkler))
                .Select(group => new SprinklerTypeCount(group.Key, group.Count()))
                .OrderByDescending(row => row.Count)
                .ThenBy(row => row.TypeName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        private static string GetTypeName(FamilyInstance sprinkler)
        {
            FamilySymbol symbol = sprinkler.Symbol;
            if (symbol == null) return UnknownValueText;
            return symbol.FamilyName + " : " + symbol.Name;
        }

        private static string DescribePipe(MEPCurve pipe)
        {
            string diameter = GetParameterText(pipe, BuiltInParameter.RBS_PIPE_DIAMETER_PARAM);
            string system = GetParameterText(pipe, BuiltInParameter.RBS_SYSTEM_NAME_PARAM);
            return string.Format("{0} pipe, system {1}", diameter, system);
        }

        private static string GetParameterText(Element element, BuiltInParameter parameterId)
        {
            Parameter parameter = element.get_Parameter(parameterId);
            if (parameter == null || !parameter.HasValue) return UnknownValueText;

            string text = parameter.AsValueString();
            if (string.IsNullOrEmpty(text)) text = parameter.AsString();
            return string.IsNullOrEmpty(text) ? UnknownValueText : text;
        }
    }
}
