using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Hangers.Helpers;
using Hangers.Models;
using KemetKit;
using Hangers.Services.Strategies;

namespace Hangers.Services
{
    /// <summary>
    /// "Update": supports of new elements are created, supports of deleted elements are deleted, supports of
    /// moved elements are replaced, gaps that became too large are filled and changed sizes are refreshed.
    /// With "Selected elements" only the selected elements and their own supports are touched; supports whose element was deleted
    /// can not be selected, so they are only removed with "All elements in the file".
    /// </summary>
    internal sealed class SupportUpdateService
    {
        private readonly Dictionary<string, SupportStrategy> _strategies = new Dictionary<string, SupportStrategy>();
        private readonly SupportRunContext _context;
        private readonly SupportTargetService _targetService;
        private readonly SupportPlacementService _placementService;

        public SupportUpdateService(SupportRunContext context, SupportTargetService targetService, SupportPlacementService placementService)
        {
            _context = context;
            _targetService = targetService;
            _placementService = placementService;
        }

        public void UpdateSupports()
        {
            List<MEPCurve> curves = _targetService.CollectChosenCurves();
            // Every family of the category (single pipes have three), not only the chosen one.
            Dictionary<int, List<FamilyInstance>> existing = ExistingSupportService.ByFamilies(
                _context.Document, HangersFamilies.NamesFor(_context.Settings.Category));

            if (!_context.Settings.SelectedOnly)
            {
                HashSet<int> currentIds = new HashSet<int>(curves.Select(curve => curve.Id.ToInt()));
                DeleteSupportsOfDeletedElements(existing, currentIds);
            }

            List<SupportTarget> targets = _targetService.SelectTargets(_targetService.BuildTargets(curves), existing.Keys);
            // Like Create: whole straight runs (see Models.StraightRun), so a run joined from several elements is spaced as one line.
            List<StraightRun> runs = new StraightRunService(_context).BuildRuns(targets);
            int done = 0;
            foreach (StraightRun run in runs)
            {
                _context.ReportProgress(++done, runs.Count, _context.Settings.Category + " " + run.FirstMember.SourceElementId);
                UpdateRun(run, existing);
            }
        }

        private void DeleteSupportsOfDeletedElements(Dictionary<int, List<FamilyInstance>> existing, HashSet<int> currentIds)
        {
            List<FamilyInstance> orphans = new List<FamilyInstance>();
            foreach (KeyValuePair<int, List<FamilyInstance>> entry in existing)
            {
                if (currentIds.Contains(entry.Key)) continue;

                // The id still exists but belongs to another category (for example a duct support while updating
                // pipes with the same family type): leave it alone.
                if (_context.SourceDocument.GetElement(entry.Key.ToElementId()) != null) continue;

                orphans.AddRange(entry.Value);
            }
            _placementService.DeleteSupports(orphans);
        }

        /// <summary>
        /// The supports of every element of the run are checked (in place: refreshed; moved: deleted), then the run is filled as one
        /// line: no support left = a new layout, otherwise the gaps longer than Max spacing get supports.
        /// </summary>
        private void UpdateRun(StraightRun run, Dictionary<int, List<FamilyInstance>> existing)
        {
            List<double> keptDistances = new List<double>();
            Dictionary<string, int> familyUse = new Dictionary<string, int>();
            foreach (SupportTarget member in run.Members)
            {
                List<FamilyInstance> own;
                if (!existing.TryGetValue(member.SourceElementId, out own) || own.Count == 0) continue;

                List<FamilyInstance> misplaced = new List<FamilyInstance>();
                List<KeyValuePair<FamilyInstance, IList<KeyValuePair<string, double>>>> inPlace =
                    new List<KeyValuePair<FamilyInstance, IList<KeyValuePair<string, double>>>>();
                foreach (FamilyInstance support in own)
                {
                    string family = support.Symbol.FamilyName;
                    int count;
                    familyUse.TryGetValue(family, out count);
                    familyUse[family] = count + 1;

                    double distanceAlong;
                    SupportPlacement expected;
                    if (IsInPlace(member, support, out distanceAlong, out expected))
                    {
                        inPlace.Add(new KeyValuePair<FamilyInstance, IList<KeyValuePair<string, double>>>(
                            support, _context.Strategy.GetExpectedValues(member, expected)));
                        keptDistances.Add(run.ToRunDistance(member, distanceAlong));
                    }
                    else
                    {
                        misplaced.Add(support);
                    }
                }

                // supports of moved elements are removed and created again
                _placementService.DeleteSupports(misplaced);
                _placementService.RefreshParameters(inPlace);
            }

            // New supports on a run that has supports take the family most used there, not the chosen one: Update completes a run,
            // it does not mix families on it. A bare run gets the chosen family.
            SupportStrategy strategy = familyUse.Count == 0
                ? _context.Strategy
                : StrategyFor(familyUse.OrderByDescending(entry => entry.Value).First().Key);

            if (keptDistances.Count == 0)
            {
                List<double> layout = _placementService.CreateInitialLayout(run);
                if (layout.Count > 0) _placementService.PlaceSupports(run, layout, strategy);
                return;
            }

            keptDistances.Sort();
            SupportSettings settings = _context.Settings;
            List<double> missing = SupportLayout.FillGaps(
                keptDistances, run.Length, settings.DistanceFromEnds, settings.MaxDistanceBetween, settings.MaxLength);
            if (missing.Count > 0) _placementService.PlaceSupports(run, missing, strategy);
        }

        /// <summary>The strategy that places a given family of the category (loaded once per Update, like the chosen one).</summary>
        private SupportStrategy StrategyFor(string familyName)
        {
            if (familyName == _context.Symbol.FamilyName) return _context.Strategy;

            SupportStrategy strategy;
            if (_strategies.TryGetValue(familyName, out strategy)) return strategy;

            FamilySymbol symbol = BuiltInFamilyLoader.LoadIntoProject(_context.Document, familyName);
            strategy = SupportStrategy.Create(_context.Settings, _context.Document, symbol, _context.SlabProbe);
            _strategies[familyName] = strategy;
            return strategy;
        }

        /// <summary>
        /// A support is in place when it is still on the element axis (in plan) and the distance to the slab it
        /// was built with is still right - so elements that moved up or down are detected as well.
        /// </summary>
        private bool IsInPlace(SupportTarget target, FamilyInstance support, out double distanceAlong, out SupportPlacement expected)
        {
            distanceAlong = 0.0;
            expected = null;
            LocationPoint location = support.Location as LocationPoint;
            if (location == null) return false;

            XYZ basePoint;
            double tolerance = _context.Strategy.GetPlanTolerance(target);
            if (!TryProjectInPlan(target, location.Point, tolerance, out distanceAlong, out basePoint)) return false;

            PlacementSkip skip;
            expected = _context.Strategy.PlanPlacement(target, basePoint, false, out skip);
            if (expected == null) return false;

            if (Differs(support, SupportParameterNames.DistanceFromSlab, expected.DistanceFromSlab)) return false;

            // Double pipes: the second pipe moved sideways (or another pipe is the nearest now): the trapeze no longer fits.
            if (expected.Sister != null && Differs(support, SupportParameterNames.DistanceToPipe2, expected.SisterAxisDistance)) return false;

            return true;
        }

        private static bool Differs(FamilyInstance support, string parameterName, double expected)
        {
            Parameter stored = support.LookupParameter(parameterName);
            return stored != null && stored.StorageType == StorageType.Double
                && Math.Abs(stored.AsDouble() - expected) > SupportConstants.SlabDistanceTolerance;
        }

        /// <summary>Projects a point on the element axis in plan; false when it is not on the element.</summary>
        private static bool TryProjectInPlan(SupportTarget target, XYZ point, double tolerance, out double distanceAlong, out XYZ basePoint)
        {
            distanceAlong = 0.0;
            basePoint = null;

            XYZ start = target.CenterLine.GetEndPoint(0);
            XYZ end = target.CenterLine.GetEndPoint(1);
            double runX = end.X - start.X;
            double runY = end.Y - start.Y;
            double planLength = Math.Sqrt(runX * runX + runY * runY);
            if (planLength < SupportConstants.VerticalRunTolerance) return false;

            double offsetX = point.X - start.X;
            double offsetY = point.Y - start.Y;
            double sideDistance = Math.Abs(offsetX * runY - offsetY * runX) / planLength;
            if (sideDistance > tolerance) return false;

            double fraction = (offsetX * runX + offsetY * runY) / (planLength * planLength);
            double alongInPlan = fraction * planLength;
            if (alongInPlan < -tolerance || alongInPlan > planLength + tolerance) return false;

            fraction = Math.Max(0.0, Math.Min(1.0, fraction));
            basePoint = start.Add(end.Subtract(start).Multiply(fraction));
            distanceAlong = fraction * target.Length;
            return true;
        }
    }
}
