using System.Collections.Generic;
using Autodesk.Revit.DB;
using Hangers.Helpers;
using Hangers.Models;

namespace Hangers.Services.Strategies
{
    /// <summary>Supports for rectangular ducts and cable trays (two rods, one on each side).</summary>
    internal sealed class RectangularSupportStrategy : SupportStrategy
    {
        private readonly bool _isDuct;
        private readonly double _rodClearance;

        public RectangularSupportStrategy(Document document, FamilySymbol symbol, SlabProbeService slabProbe, bool isDuct)
            : base(document, symbol, slabProbe)
        {
            _isDuct = isDuct;
            _rodClearance = FamilyParameterHelper.ReadTypeLength(symbol, SupportParameterNames.InnerClearance);
        }

        public override SupportPlacement PlanPlacement(SupportTarget target, XYZ basePoint, bool requireBothRods, out PlacementSkip skip)
        {
            double insulation = _isDuct ? target.InsulationThickness : 0.0;
            double rodOffset = (target.Width / 2.0) + insulation + _rodClearance;
            XYZ point1 = basePoint.Add(target.SideDirection.Multiply(rodOffset));
            XYZ point2 = basePoint.Add(target.OppositeSideDirection.Multiply(rodOffset));

            SlabHit host;
            double distance, rod1Reduction, rod2Reduction;
            if (!TryChooseHostSlab(SlabProbe.FindSlabAbove(point1), SlabProbe.FindSlabAbove(point2), requireBothRods,
                                   out host, out distance, out rod1Reduction, out rod2Reduction, out skip))
                return null;

            return new SupportPlacement
            {
                HostFace = host.Face,
                Location = basePoint,
                Direction = target.OppositeSideDirection,
                DistanceFromSlab = distance,
                Rod1Reduction = rod1Reduction,
                Rod2Reduction = rod2Reduction,
                HostIsBeam = host.IsBeam
            };
        }

        public override FamilyInstance CreateSupport(SupportTarget target, SupportPlacement placement)
        {
            FamilyInstance support = PlaceInstance(placement);
            FamilyParameterHelper.SetValue(support, SupportParameterNames.DistanceFromSlab, placement.DistanceFromSlab);
            FamilyParameterHelper.SetValue(support, SupportParameterNames.Rod1, placement.Rod1Reduction);
            FamilyParameterHelper.SetValue(support, SupportParameterNames.Rod2, placement.Rod2Reduction);
            FamilyParameterHelper.SetValue(support, SupportParameterNames.IsDuct, _isDuct ? 1 : 0);
            FamilyParameterHelper.SetValue(support, SupportParameterNames.DuctWidth, target.Width);
            FamilyParameterHelper.SetValue(support, SupportParameterNames.DuctHeight, target.Height);
            FamilyParameterHelper.SetValue(support, SupportParameterNames.InsulationThickness, _isDuct ? target.InsulationThickness : 0.0);
            if (_isDuct) FamilyParameterHelper.SetValue(support, SupportParameterNames.Slope, target.Slope);
            else FamilyParameterHelper.SetValue(support, SupportParameterNames.Degree, target.SlopeDegrees * SupportConstants.RadiansPerDegree);
            FamilyParameterHelper.SetValue(support, SupportParameterNames.SourceElementId, target.SourceElementId);
            return support;
        }

        public override IList<KeyValuePair<string, double>> GetExpectedValues(SupportTarget target, SupportPlacement placement)
        {
            List<KeyValuePair<string, double>> values = new List<KeyValuePair<string, double>>();
            values.Add(Pair(SupportParameterNames.DuctWidth, target.Width));
            values.Add(Pair(SupportParameterNames.DuctHeight, target.Height));
            values.Add(Pair(SupportParameterNames.InsulationThickness, _isDuct ? target.InsulationThickness : 0.0));
            if (_isDuct) values.Add(Pair(SupportParameterNames.Slope, target.Slope));
            else values.Add(Pair(SupportParameterNames.Degree, target.SlopeDegrees * SupportConstants.RadiansPerDegree));
            return values;
        }
    }
}
