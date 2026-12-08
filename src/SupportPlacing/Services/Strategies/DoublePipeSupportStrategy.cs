using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using SupportPlacing.Helpers;
using SupportPlacing.Models;

namespace SupportPlacing.Services.Strategies
{
    /// <summary>Supports shared by two parallel pipes at the same elevation (trapeze with two rods).</summary>
    internal sealed class DoublePipeSupportStrategy : SupportStrategy
    {
        private readonly double _rodClearance;
        private readonly double _roundRodClearance;
        private readonly double _maxSisterDistance;

        public DoublePipeSupportStrategy(Document document, FamilySymbol symbol, SlabProbeService slabProbe, double maxSisterDistance)
            : base(document, symbol, slabProbe)
        {
            _rodClearance = FamilyParameterHelper.ReadTypeLength(symbol, SupportParameterNames.RodClearance);
            _roundRodClearance = FamilyParameterHelper.ReadTypeLength(symbol, SupportParameterNames.RoundRodClearance);
            _maxSisterDistance = maxSisterDistance;
        }

        public override SupportPlacement PlanPlacement(SupportTarget target, XYZ basePoint)
        {
            // 1) the nearest sister pipe, looking to both sides of the first pipe
            SupportTarget sister = null;
            bool isOnSideDirection = true;
            double bestSurfaceDistance = double.MaxValue;
            double bestAxisDistance = 0.0;

            foreach (SupportTarget candidate in target.SisterCandidates)
            {
                double surfaceDistance, axisDistance;
                bool candidateIsOnSideDirection;
                if (!TryReachSister(target, candidate, basePoint, out surfaceDistance, out axisDistance, out candidateIsOnSideDirection))
                    continue;

                if (surfaceDistance < bestSurfaceDistance)
                {
                    sister = candidate;
                    bestSurfaceDistance = surfaceDistance;
                    bestAxisDistance = axisDistance;
                    isOnSideDirection = candidateIsOnSideDirection;
                }
            }
            if (sister == null || bestSurfaceDistance > _maxSisterDistance) return null;

            // 2) the rods go outside both pipes: one ray on each outer side
            XYZ towardSister = isOnSideDirection ? target.SideDirection : target.OppositeSideDirection;
            double rodOffset1 = (target.OuterDiameter / 2.0) + target.InsulationThickness + _rodClearance + _roundRodClearance;
            double rodOffset2 = (sister.OuterDiameter / 2.0) + sister.InsulationThickness + _rodClearance + _roundRodClearance + bestAxisDistance;
            XYZ point1 = basePoint.Add(towardSister.Negate().Multiply(rodOffset1));
            XYZ point2 = basePoint.Add(towardSister.Multiply(rodOffset2));

            SlabHit host;
            double distance, rod1Reduction, rod2Reduction;
            if (!TryChooseHostSlab(SlabProbe.FindSlabAbove(point1), SlabProbe.FindSlabAbove(point2),
                                   out host, out distance, out rod1Reduction, out rod2Reduction))
                return null;

            return new SupportPlacement
            {
                HostFace = host.Face,
                Location = basePoint,
                Direction = towardSister,
                DistanceFromSlab = distance,
                Rod1Reduction = rod1Reduction,
                Rod2Reduction = rod2Reduction,
                Sister = sister,
                SisterAxisDistance = bestAxisDistance
            };
        }

        /// <summary>
        /// Geometric version of "shoot a horizontal ray from pipe 1 and see whether it hits pipe 2".
        /// surfaceDistance = distance from the point on pipe 1 to the surface of the sister,
        /// axisDistance = distance to its axis.
        /// </summary>
        private static bool TryReachSister(SupportTarget target, SupportTarget candidate, XYZ point,
                                           out double surfaceDistance, out double axisDistance, out bool isOnSideDirection)
        {
            surfaceDistance = 0.0;
            axisDistance = 0.0;
            isOnSideDirection = true;

            XYZ candidateStart = candidate.CenterLine.GetEndPoint(0);
            double along = point.Subtract(candidateStart).DotProduct(candidate.Direction);
            if (along < 0.0 || along > candidate.Length) return false;     // the sister does not exist at this position

            XYZ foot = candidateStart.Add(candidate.Direction.Multiply(along));
            XYZ toSister = foot.Subtract(point);
            axisDistance = toSister.GetLength();

            double sideOffset = toSister.DotProduct(target.SideDirection);  // signed horizontal offset
            if (Math.Abs(sideOffset) < SupportConstants.LengthTolerance) return false;

            double radius = candidate.OuterDiameter / 2.0;
            double heightOffset = toSister.Z;
            if (Math.Abs(heightOffset) >= radius) return false;             // the ray passes above or below the sister

            surfaceDistance = Math.Abs(sideOffset) - Math.Sqrt((radius * radius) - (heightOffset * heightOffset));
            isOnSideDirection = sideOffset > 0.0;
            return true;
        }

        public override FamilyInstance CreateSupport(SupportTarget target, SupportPlacement placement)
        {
            FamilyInstance support = PlaceInstance(placement);
            FamilyParameterHelper.SetValue(support, SupportParameterNames.DistanceFromSlab, placement.DistanceFromSlab);
            FamilyParameterHelper.SetValue(support, SupportParameterNames.Rod1, placement.Rod1Reduction);
            FamilyParameterHelper.SetValue(support, SupportParameterNames.Rod2, placement.Rod2Reduction);
            FamilyParameterHelper.SetValue(support, SupportParameterNames.DistanceToPipe2, placement.SisterAxisDistance);
            FamilyParameterHelper.SetValue(support, SupportParameterNames.Insulation1, target.InsulationThickness);
            FamilyParameterHelper.SetValue(support, SupportParameterNames.Insulation2, placement.Sister.InsulationThickness);
            FamilyParameterHelper.SetValue(support, SupportParameterNames.PipeDiameter1, target.OuterDiameter);
            FamilyParameterHelper.SetValue(support, SupportParameterNames.PipeDiameter2, placement.Sister.OuterDiameter);
            FamilyParameterHelper.SetValue(support, SupportParameterNames.SourceElementId, target.SourceElementId);
            return support;
        }

        public override IList<KeyValuePair<string, double>> GetExpectedValues(SupportTarget target)
        {
            List<KeyValuePair<string, double>> values = new List<KeyValuePair<string, double>>();
            values.Add(Pair(SupportParameterNames.PipeDiameter1, target.OuterDiameter));
            values.Add(Pair(SupportParameterNames.Insulation1, target.InsulationThickness));
            return values;
        }
    }
}
