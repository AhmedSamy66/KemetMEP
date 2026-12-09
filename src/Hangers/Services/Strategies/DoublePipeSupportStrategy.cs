using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using Hangers.Helpers;
using Hangers.Models;

namespace Hangers.Services.Strategies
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

        public override SupportPlacement PlanPlacement(SupportTarget target, XYZ basePoint, bool requireBothRods, out PlacementSkip skip)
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
            if (sister == null || bestSurfaceDistance > _maxSisterDistance)
            {
                skip = PlacementSkip.NoSister;
                return null;
            }

            // 2) the rods go outside both pipes: one ray on each outer side
            XYZ towardSister = isOnSideDirection ? target.SideDirection : target.OppositeSideDirection;
            double rodOffset1 = (target.OuterDiameter / 2.0) + target.InsulationThickness + _rodClearance + _roundRodClearance;
            double rodOffset2 = (sister.OuterDiameter / 2.0) + sister.InsulationThickness + _rodClearance + _roundRodClearance + bestAxisDistance;
            XYZ point1 = basePoint.Add(towardSister.Negate().Multiply(rodOffset1));
            XYZ point2 = basePoint.Add(towardSister.Multiply(rodOffset2));

            SlabHit host;
            double distance, rod1Reduction, rod2Reduction;
            if (!TryChooseHostSlab(SlabProbe.FindSlabAbove(point1), SlabProbe.FindSlabAbove(point2), requireBothRods,
                                   out host, out distance, out rod1Reduction, out rod2Reduction, out skip))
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
                SisterAxisDistance = bestAxisDistance,
                HostIsBeam = host.IsBeam
            };
        }

        /// <summary>
        /// Is the candidate a sister at this support? It must exist straight across (in plan) from the point, and the bottoms of the
        /// two insulated pipes must meet there (the trapeze sits under both). Any sizes pair up: the old test - a horizontal ray from
        /// the axis of pipe 1 must hit pipe 2 - failed from a large pipe to a small one.
        /// surfaceDistance = gap between the two pipes (outer surface to outer surface, in plan),
        /// axisDistance = horizontal distance between the axes (old: the slanted 3D distance, too long when the sizes differ).
        /// </summary>
        private static bool TryReachSister(SupportTarget target, SupportTarget candidate, XYZ point,
                                           out double surfaceDistance, out double axisDistance, out bool isOnSideDirection)
        {
            surfaceDistance = 0.0;
            axisDistance = 0.0;
            isOnSideDirection = true;

            // the point of the candidate's axis straight across from the support point, in plan
            XYZ candidateStart = candidate.CenterLine.GetEndPoint(0);
            XYZ direction = candidate.Direction;
            double horizontal = Math.Sqrt(direction.X * direction.X + direction.Y * direction.Y);
            XYZ offset = point.Subtract(candidateStart);
            double along = (offset.X * direction.X + offset.Y * direction.Y) / (horizontal * horizontal);
            if (along < 0.0 || along > candidate.Length) return false;     // the sister does not exist at this position
            XYZ foot = candidateStart.Add(direction.Multiply(along));

            double targetBottom = point.Z - target.BottomOffset;
            double sisterBottom = foot.Z - candidate.BottomOffset;
            if (Math.Abs(targetBottom - sisterBottom) > SupportConstants.SisterBottomTolerance) return false;

            double sideOffset = foot.Subtract(point).DotProduct(target.SideDirection);   // signed horizontal offset
            axisDistance = Math.Abs(sideOffset);
            surfaceDistance = axisDistance - (target.OuterDiameter / 2.0) - (candidate.OuterDiameter / 2.0);
            if (surfaceDistance <= 0.0) return false;                       // overlapping pipes: not a pair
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

        public override IList<KeyValuePair<string, double>> GetExpectedValues(SupportTarget target, SupportPlacement placement)
        {
            List<KeyValuePair<string, double>> values = new List<KeyValuePair<string, double>>();
            values.Add(Pair(SupportParameterNames.PipeDiameter1, target.OuterDiameter));
            values.Add(Pair(SupportParameterNames.Insulation1, target.InsulationThickness));
            if (placement != null && placement.Sister != null)
            {
                // the second pipe too (old Update compared the first pipe only)
                values.Add(Pair(SupportParameterNames.PipeDiameter2, placement.Sister.OuterDiameter));
                values.Add(Pair(SupportParameterNames.Insulation2, placement.Sister.InsulationThickness));
            }
            return values;
        }
    }
}
