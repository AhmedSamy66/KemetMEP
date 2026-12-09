using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using Hangers.Helpers;
using Hangers.Models;

namespace Hangers.Services.Strategies
{
    /// <summary>Supports for single pipes (the support sits on the slab, directly above the pipe).</summary>
    internal sealed class SinglePipeSupportStrategy : SupportStrategy
    {
        public SinglePipeSupportStrategy(Document document, FamilySymbol symbol, SlabProbeService slabProbe)
            : base(document, symbol, slabProbe)
        {
        }

        public override SupportPlacement PlanPlacement(SupportTarget target, XYZ basePoint, bool requireBothRods, out PlacementSkip skip)
        {
            SlabHit slab = SlabProbe.FindSlabAbove(basePoint);
            skip = slab == null ? PlacementSkip.NoSlab : PlacementSkip.None;
            if (slab == null) return null;

            return new SupportPlacement
            {
                HostFace = slab.Face,
                Location = slab.Point,
                Direction = target.SideDirection,
                DistanceFromSlab = slab.Distance,
                HostIsBeam = slab.IsBeam
            };
        }

        public override FamilyInstance CreateSupport(SupportTarget target, SupportPlacement placement)
        {
            FamilyInstance support = PlaceInstance(placement);
            FamilyParameterHelper.SetValue(support, SupportParameterNames.PipeDiameter, target.FilterDimension);
            FamilyParameterHelper.SetValue(support, SupportParameterNames.PipeOutsideDiameter, target.OuterDiameter);
            FamilyParameterHelper.SetValueIfPresent(support, SupportParameterNames.SourceElementId, target.SourceElementId);
            FamilyParameterHelper.SetValue(support, SupportParameterNames.InsulationThickness, target.InsulationThickness);
            FamilyParameterHelper.SetValue(support, SupportParameterNames.DistanceFromSlab, placement.DistanceFromSlab);
            return support;
        }

        public override IList<KeyValuePair<string, double>> GetExpectedValues(SupportTarget target, SupportPlacement placement)
        {
            List<KeyValuePair<string, double>> values = new List<KeyValuePair<string, double>>();
            values.Add(Pair(SupportParameterNames.PipeDiameter, target.FilterDimension));
            values.Add(Pair(SupportParameterNames.PipeOutsideDiameter, target.OuterDiameter));
            values.Add(Pair(SupportParameterNames.InsulationThickness, target.InsulationThickness));
            return values;
        }

        /// <summary>A quarter of the pipe diameter, like the old add-in.</summary>
        public override double GetPlanTolerance(SupportTarget target)
        {
            return Math.Max(SupportConstants.PlanPositionTolerance, target.FilterDimension / 4.0);
        }
    }
}
