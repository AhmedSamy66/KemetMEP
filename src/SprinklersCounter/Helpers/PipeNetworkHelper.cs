using System.Collections.Generic;
using Autodesk.Revit.DB;
using SprinklersCounter.Models;

namespace SprinklersCounter.Helpers
{
    /// <summary>Questions about pipes, fittings, sprinklers and their connectors.</summary>
    internal static class PipeNetworkHelper
    {
        private const double FallbackPipeRadius = 0.1; // feet, used when the pipe has no diameter parameter

        /// <summary>Categories of the elements that can be picked as the start pipe.</summary>
        private static readonly HashSet<BuiltInCategory> PipeCurveCategories = new HashSet<BuiltInCategory>
        {
            BuiltInCategory.OST_PipeCurves,
            BuiltInCategory.OST_FlexPipeCurves,
            BuiltInCategory.OST_PlaceHolderPipes
        };

        /// <summary>The network is walked only through these categories. Equipment, tanks and other elements end the walk.</summary>
        private static readonly HashSet<BuiltInCategory> PassThroughCategories = new HashSet<BuiltInCategory>
        {
            BuiltInCategory.OST_PipeCurves,
            BuiltInCategory.OST_FlexPipeCurves,
            BuiltInCategory.OST_PlaceHolderPipes,
            BuiltInCategory.OST_PipeFitting,
            BuiltInCategory.OST_PipeAccessory
        };

        public static BuiltInCategory GetBuiltInCategory(Element element)
        {
            if (element == null || element.Category == null) return BuiltInCategory.INVALID;
            return element.Category.BuiltInCategory;
        }

        /// <summary>A straight or flexible pipe (including a placeholder pipe) that has a location curve.</summary>
        public static bool IsPipeCurve(Element element)
        {
            return element is MEPCurve
                && element.Location is LocationCurve
                && PipeCurveCategories.Contains(GetBuiltInCategory(element));
        }

        public static bool IsSprinkler(Element element)
        {
            return element is FamilyInstance && GetBuiltInCategory(element) == BuiltInCategory.OST_Sprinklers;
        }

        public static bool IsPassThrough(Element element)
        {
            return PassThroughCategories.Contains(GetBuiltInCategory(element));
        }

        /// <summary>The piping connectors of a pipe, fitting or accessory (empty when the element has none).</summary>
        public static IList<Connector> GetPipingConnectors(Element element)
        {
            var result = new List<Connector>();
            ConnectorManager manager = GetConnectorManager(element);
            if (manager == null) return result;

            foreach (Connector connector in manager.Connectors)
            {
                if (connector.ConnectorType != ConnectorType.Logical && connector.Domain == Domain.DomainPiping)
                {
                    result.Add(connector);
                }
            }
            return result;
        }

        /// <summary>The connectors that are physically connected to this one (piping domain only).</summary>
        public static IList<Connector> GetConnectedConnectors(Connector connector)
        {
            var result = new List<Connector>();
            foreach (Connector other in connector.AllRefs)
            {
                if (other.ConnectorType != ConnectorType.Logical && other.Domain == Domain.DomainPiping)
                {
                    result.Add(other);
                }
            }
            return result;
        }

        /// <summary>The connector of a pipe that sits at the given end of its location curve.</summary>
        public static Connector GetEndConnector(MEPCurve pipe, PipeEnd end)
        {
            LocationCurve location = pipe.Location as LocationCurve;
            if (location == null || pipe.ConnectorManager == null) return null;

            XYZ endPoint = location.Curve.GetEndPoint((int)end);
            Connector nearest = null;
            double nearestDistance = double.MaxValue;
            foreach (Connector connector in pipe.ConnectorManager.Connectors)
            {
                if (connector.ConnectorType == ConnectorType.Logical) continue;

                double distance = connector.Origin.DistanceTo(endPoint);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = connector;
                }
            }
            return nearest;
        }

        /// <summary>Outer radius of the pipe in feet (inner diameter when there is no outer one, a small default when neither exists).</summary>
        public static double GetPipeRadius(MEPCurve pipe)
        {
            BuiltInParameter[] diameterParameters =
            {
                BuiltInParameter.RBS_PIPE_OUTER_DIAMETER,
                BuiltInParameter.RBS_PIPE_DIAMETER_PARAM
            };

            foreach (BuiltInParameter parameterId in diameterParameters)
            {
                Parameter parameter = pipe.get_Parameter(parameterId);
                if (parameter != null && parameter.HasValue && parameter.AsDouble() > 0.0)
                {
                    return parameter.AsDouble() / 2.0;
                }
            }
            return FallbackPipeRadius;
        }

        /// <summary>Connector.Id is only unique inside its owner, so the owner is compared too.</summary>
        public static bool IsSameConnector(Connector first, Connector second)
        {
            return first.Id == second.Id && first.Owner.Id == second.Owner.Id;
        }

        private static ConnectorManager GetConnectorManager(Element element)
        {
            MEPCurve curve = element as MEPCurve;
            if (curve != null) return curve.ConnectorManager;

            FamilyInstance instance = element as FamilyInstance;
            if (instance != null && instance.MEPModel != null) return instance.MEPModel.ConnectorManager;

            return null;
        }
    }
}
