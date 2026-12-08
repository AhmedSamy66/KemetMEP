using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using SupportPlacing.Helpers;
using SupportPlacing.Models;

namespace SupportPlacing.Services
{
    /// <summary>
    /// "Update": supports of new elements are created, supports of deleted elements are deleted, supports of
    /// moved elements are replaced, gaps that became too large are filled and changed sizes are refreshed.
    /// It always looks at every element of the category (the Selected / All choice only applies to Create).
    /// </summary>
    internal sealed class SupportUpdateService
    {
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
            List<MEPCurve> curves = _targetService.CollectAllCurves();
            HashSet<int> currentIds = new HashSet<int>(curves.Select(curve => curve.Id.ToInt()));
            Dictionary<int, List<FamilyInstance>> existing = CollectExistingSupports();

            DeleteSupportsOfDeletedElements(existing, currentIds);

            List<SupportTarget> targets = _targetService.SelectTargets(_targetService.BuildTargets(curves), existing.Keys);
            int done = 0;
            foreach (SupportTarget target in targets)
            {
                _context.ReportProgress(++done, targets.Count, _context.Settings.Category + " " + target.SourceElementId);

                List<FamilyInstance> own;
                if (existing.TryGetValue(target.SourceElementId, out own) && own.Count > 0)
                {
                    UpdateExistingSupports(target, own);
                }
                else
                {
                    List<double> layout = _placementService.CreateInitialLayout(target);
                    if (layout.Count > 0) _placementService.PlaceSupports(target, layout);
                }
            }
        }

        private Dictionary<int, List<FamilyInstance>> CollectExistingSupports()
        {
            Dictionary<int, List<FamilyInstance>> supportsByElement = new Dictionary<int, List<FamilyInstance>>();

            IEnumerable<Element> instances = new FilteredElementCollector(_context.Document)
                .OfClass(typeof(FamilyInstance))
                .WherePasses(new FamilyInstanceFilter(_context.Document, _context.Symbol.Id));

            foreach (Element element in instances)
            {
                FamilyInstance support = element as FamilyInstance;
                if (support == null) continue;

                Parameter idParameter = support.LookupParameter(SupportParameterNames.SourceElementId);
                if (idParameter == null || idParameter.StorageType != StorageType.Integer) continue;

                int elementId = idParameter.AsInteger();
                List<FamilyInstance> supports;
                if (!supportsByElement.TryGetValue(elementId, out supports))
                {
                    supports = new List<FamilyInstance>();
                    supportsByElement[elementId] = supports;
                }
                supports.Add(support);
            }
            return supportsByElement;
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

        private void UpdateExistingSupports(SupportTarget target, List<FamilyInstance> supports)
        {
            List<FamilyInstance> misplaced = new List<FamilyInstance>();
            List<KeyValuePair<double, FamilyInstance>> inPlace = new List<KeyValuePair<double, FamilyInstance>>();

            foreach (FamilyInstance support in supports)
            {
                double distanceAlong;
                if (IsInPlace(target, support, out distanceAlong))
                    inPlace.Add(new KeyValuePair<double, FamilyInstance>(distanceAlong, support));
                else
                    misplaced.Add(support);
            }

            // supports of moved elements are removed and created again
            _placementService.DeleteSupports(misplaced);
            _placementService.RefreshParameters(target, inPlace.Select(entry => entry.Value).ToList());

            if (inPlace.Count == 0)
            {
                List<double> layout = _placementService.CreateInitialLayout(target);
                if (layout.Count > 0) _placementService.PlaceSupports(target, layout);
                return;
            }

            inPlace.Sort((a, b) => a.Key.CompareTo(b.Key));
            List<double> existingDistances = inPlace.Select(entry => entry.Key).ToList();
            List<double> missing = SupportLayoutHelper.CreateGapFillLayout(
                existingDistances, target.Length, _context.Settings.MaxDistanceBetween);
            if (missing.Count > 0) _placementService.PlaceSupports(target, missing);
        }

        /// <summary>
        /// A support is in place when it is still on the element axis (in plan) and the distance to the slab it
        /// was built with is still right - so elements that moved up or down are detected as well.
        /// </summary>
        private bool IsInPlace(SupportTarget target, FamilyInstance support, out double distanceAlong)
        {
            distanceAlong = 0.0;
            LocationPoint location = support.Location as LocationPoint;
            if (location == null) return false;

            XYZ basePoint;
            double tolerance = _context.Strategy.GetPlanTolerance(target);
            if (!TryProjectInPlan(target, location.Point, tolerance, out distanceAlong, out basePoint)) return false;

            SupportPlacement expected = _context.Strategy.PlanPlacement(target, basePoint);
            if (expected == null) return false;

            Parameter storedDistance = support.LookupParameter(SupportParameterNames.DistanceFromSlab);
            if (storedDistance != null &&
                Math.Abs(storedDistance.AsDouble() - expected.DistanceFromSlab) > SupportConstants.SlabDistanceTolerance)
                return false;

            return true;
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
