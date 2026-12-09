using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Hangers.Helpers;
using Hangers.Models;
using Hangers.Services.Strategies;
using KemetKit;

namespace Hangers.Services
{
    /// <summary>Creates, refreshes and deletes the support instances (all the Revit transactions live here).</summary>
    internal sealed class SupportPlacementService
    {
        private readonly SupportRunContext _context;

        public SupportPlacementService(SupportRunContext context)
        {
            _context = context;
        }

        /// <summary>Support positions along a whole straight run (distances from its first end).</summary>
        public List<double> CreateInitialLayout(StraightRun run)
        {
            SupportSettings settings = _context.Settings;
            return SupportLayout.Create(
                run.Length, settings.MinLength, settings.MaxLength, settings.DistanceFromEnds, settings.MaxDistanceBetween);
        }

        /// <summary>
        /// Places supports at positions along a straight run, each on (and locked to) the element under it. Speed (old add-in: one
        /// transaction per support and per lock, one temporary section per element): one transaction for the whole run - each support
        /// in its own sub-transaction, so one that fails does not take the others with it - and one section for the whole run.
        /// The section still gets its own transactions, exactly as before: the vertical lock made in it outlives it (tested in Revit).
        /// </summary>
        /// <param name="strategy">The family to place (Update: the family already on the run); null = the chosen one.</param>
        public void PlaceSupports(StraightRun run, IEnumerable<double> runDistances, SupportStrategy strategy = null)
        {
            strategy = strategy ?? _context.Strategy;
            Dictionary<SupportTarget, List<double>> byMember = run.SplitByMember(runDistances);
            if (byMember.Count == 0) return;

            ViewSection section = null;
            try
            {
                if (_context.CanLock && run.FirstMember.IsFlat) section = _context.LockService.CreateSection(run);
                PlaceInOneTransaction(byMember, section, strategy);
            }
            finally
            {
                if (_context.LockService != null) _context.LockService.DeleteSection(section);
            }
        }

        private void PlaceInOneTransaction(Dictionary<SupportTarget, List<double>> byMember, ViewSection section, SupportStrategy strategy)
        {
            Document document = _context.Document;
            List<PlacedSupport> placed = new List<PlacedSupport>();
            bool cancelled = false;

            using (Transaction transaction = new Transaction(document, "Place Supports"))
            {
                try
                {
                    transaction.Start();
                    FailureHandlingOptions options = transaction.GetFailureHandlingOptions();
                    options.SetFailuresPreprocessor(new WarningSuppressor());
                    transaction.SetFailureHandlingOptions(options);

                    try
                    {
                        foreach (KeyValuePair<SupportTarget, List<double>> entry in byMember)
                        {
                            SupportTarget target = entry.Key;
                            foreach (double distance in entry.Value)
                            {
                                _context.ThrowIfCancelled();

                                XYZ basePoint = target.CenterLine.GetEndPoint(0).Add(target.Direction.Multiply(distance));
                                PlacementSkip skip;
                                SupportPlacement placement = strategy.PlanPlacement(target, basePoint, true, out skip);
                                if (placement == null)
                                {
                                    _context.Report.CountSkip(skip);
                                    continue;
                                }

                                FamilyInstance support = CreateSupport(strategy, target, placement);
                                if (support != null) placed.Add(new PlacedSupport { Support = support, Target = target, Placement = placement });
                            }
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        cancelled = true;   // keep what is placed so far, as before
                    }

                    int notLocked = 0;
                    if (_context.CanLock && placed.Count > 0)
                    {
                        document.Regenerate();   // the new supports need their geometry for the lock references
                        foreach (PlacedSupport item in placed)
                        {
                            if (!LockSupport(item.Support, item.Target, item.Placement, section)) notLocked++;
                        }
                    }

                    if (transaction.Commit() == TransactionStatus.Committed)
                    {
                        _context.Report.CreatedCount += placed.Count;
                        _context.Report.OnBeamCount += placed.Count(item => item.Placement.HostIsBeam);
                        _context.Report.NotLockedCount += notLocked;
                    }
                    else if (placed.Count > 0)
                    {
                        _context.Report.AddError("Revit rejected the supports of a straight run (" + placed.Count + " supports).");
                    }
                }
                catch (Exception)
                {
                    if (transaction.GetStatus() == TransactionStatus.Started) transaction.RollBack();
                    throw;
                }
            }

            if (cancelled) throw new OperationCanceledException();
        }

        private bool LockSupport(FamilyInstance support, SupportTarget target, SupportPlacement placement, ViewSection section)
        {
            if (placement.Sister != null)
                return _context.LockService.LockToPipes(support, target.Curve, placement.Sister.Curve, section);
            return _context.LockService.LockToElement(support, target.Curve, section);
        }

        /// <summary>One support in its own sub-transaction of the run's transaction: a failure rolls back this support only.</summary>
        private FamilyInstance CreateSupport(SupportStrategy strategy, SupportTarget target, SupportPlacement placement)
        {
            using (SubTransaction transaction = new SubTransaction(_context.Document))
            {
                try
                {
                    transaction.Start();
                    FamilyInstance support = strategy.CreateSupport(target, placement);
                    transaction.Commit();
                    return support;
                }
                catch (Exception ex)
                {
                    if (transaction.GetStatus() == TransactionStatus.Started) transaction.RollBack();
                    _context.Report.AddError(ex.Message);
                    return null;
                }
            }
        }

        private sealed class PlacedSupport
        {
            public FamilyInstance Support;
            public SupportTarget Target;
            public SupportPlacement Placement;
        }

        /// <summary>
        /// Writes the new element values into supports whose element was resized, re-insulated or re-sloped. Each support has its own
        /// expected values (double pipes: its own second pipe).
        /// </summary>
        public void RefreshParameters(IList<KeyValuePair<FamilyInstance, IList<KeyValuePair<string, double>>>> supports)
        {
            List<KeyValuePair<FamilyInstance, IList<KeyValuePair<string, double>>>> outdated =
                supports.Where(entry => IsOutdated(entry.Key, entry.Value)).ToList();
            if (outdated.Count == 0) return;

            using (Transaction transaction = new Transaction(_context.Document, "Modify Support"))
            {
                try
                {
                    transaction.Start();
                    foreach (KeyValuePair<FamilyInstance, IList<KeyValuePair<string, double>>> entry in outdated)
                    {
                        FamilyInstance support = entry.Key;
                        foreach (KeyValuePair<string, double> value in entry.Value)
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
