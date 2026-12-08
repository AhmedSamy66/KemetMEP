using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using SupportPlacing.Helpers;
using SupportPlacing.Models;

namespace SupportPlacing.Services
{
    /// <summary>Creates, refreshes and deletes the support instances (all the Revit transactions live here).</summary>
    internal sealed class SupportPlacementService
    {
        private readonly SupportRunContext _context;

        public SupportPlacementService(SupportRunContext context)
        {
            _context = context;
        }

        public List<double> CreateInitialLayout(SupportTarget target)
        {
            SupportSettings settings = _context.Settings;
            return SupportLayoutHelper.CreateInitialLayout(
                target.Length, settings.MinLength, settings.MaxLength, settings.DistanceFromEnds, settings.MaxDistanceBetween);
        }

        /// <summary>Places supports at the given distances from the element start and locks them to the element.</summary>
        public void PlaceSupports(SupportTarget target, IList<double> distances)
        {
            ViewSection section = null;
            try
            {
                if (_context.CanLock && target.IsFlat) section = _context.LockService.CreateSection(target.Curve);

                foreach (double distance in distances)
                {
                    _context.ThrowIfCancelled();

                    XYZ basePoint = target.CenterLine.GetEndPoint(0).Add(target.Direction.Multiply(distance));
                    SupportPlacement placement = _context.Strategy.PlanPlacement(target, basePoint);
                    if (placement == null)
                    {
                        _context.Report.NoSlabCount++;
                        continue;
                    }

                    FamilyInstance support = CreateSupport(target, placement);
                    if (support == null) continue;
                    _context.Report.CreatedCount++;

                    if (_context.CanLock && !LockSupport(support, target, placement, section))
                        _context.Report.NotLockedCount++;
                }
            }
            finally
            {
                if (_context.LockService != null) _context.LockService.DeleteSection(section);
            }
        }

        private bool LockSupport(FamilyInstance support, SupportTarget target, SupportPlacement placement, ViewSection section)
        {
            if (placement.Sister != null)
                return _context.LockService.LockToPipes(support, target.Curve, placement.Sister.Curve, section);
            return _context.LockService.LockToElement(support, target.Curve, section);
        }

        private FamilyInstance CreateSupport(SupportTarget target, SupportPlacement placement)
        {
            Document document = _context.Document;
            using (Transaction transaction = new Transaction(document, "Support Placing"))
            {
                try
                {
                    transaction.Start();
                    FailureHandlingOptions options = transaction.GetFailureHandlingOptions();
                    options.SetFailuresPreprocessor(new WarningSuppressor());
                    transaction.SetFailureHandlingOptions(options);

                    FamilyInstance support = _context.Strategy.CreateSupport(target, placement);

                    if (transaction.Commit() != TransactionStatus.Committed)
                    {
                        _context.Report.AddError("Revit rejected the placement of a support.");
                        return null;
                    }
                    return support;
                }
                catch (Exception ex)
                {
                    RollBackIfStarted(transaction);
                    _context.Report.AddError(ex.Message);
                    return null;
                }
            }
        }

        /// <summary>Writes the new element values into supports whose element was resized, re-insulated or re-sloped.</summary>
        public void RefreshParameters(SupportTarget target, IList<FamilyInstance> supports)
        {
            if (supports.Count == 0) return;

            IList<KeyValuePair<string, double>> expected = _context.Strategy.GetExpectedValues(target);
            List<FamilyInstance> outdated = supports.Where(support => IsOutdated(support, expected)).ToList();
            if (outdated.Count == 0) return;

            using (Transaction transaction = new Transaction(_context.Document, "Modify Support"))
            {
                try
                {
                    transaction.Start();
                    foreach (FamilyInstance support in outdated)
                    {
                        foreach (KeyValuePair<string, double> value in expected)
                        {
                            Parameter parameter = support.LookupParameter(value.Key);
                            if (parameter != null && !parameter.IsReadOnly && parameter.StorageType == StorageType.Double)
                                parameter.Set(value.Value);
                        }
                    }
                    transaction.Commit();
                    _context.Report.RefreshedCount += outdated.Count;
                }
                catch (Exception ex)
                {
                    RollBackIfStarted(transaction);
                    _context.Report.AddError(ex.Message);
                }
            }
        }

        private static bool IsOutdated(FamilyInstance support, IList<KeyValuePair<string, double>> expected)
        {
            foreach (KeyValuePair<string, double> value in expected)
            {
                Parameter parameter = support.LookupParameter(value.Key);
                if (parameter == null || parameter.StorageType != StorageType.Double) continue;
                if (Math.Abs(parameter.AsDouble() - value.Value) > SupportConstants.ParameterTolerance) return true;
            }
            return false;
        }

        public void DeleteSupports(IList<FamilyInstance> supports)
        {
            List<ElementId> ids = supports.Where(support => support.IsValidObject).Select(support => support.Id).ToList();
            if (ids.Count == 0) return;

            using (Transaction transaction = new Transaction(_context.Document, "Delete Supports"))
            {
                try
                {
                    transaction.Start();
                    _context.Document.Delete(ids);
                    transaction.Commit();
                    _context.Report.DeletedCount += ids.Count;
                }
                catch (Exception ex)
                {
                    RollBackIfStarted(transaction);
                    _context.Report.AddError(ex.Message);
                }
            }
        }

        private static void RollBackIfStarted(Transaction transaction)
        {
            if (transaction.GetStatus() == TransactionStatus.Started) transaction.RollBack();
        }
    }
}
