using System;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using SupportPlacing.Helpers;
using SupportPlacing.Models;
using SupportPlacing.Services.Strategies;
using KemetKit;

namespace SupportPlacing.Services
{
    /// <summary>Entry point of the work: validates the request, prepares the context and runs Create or Update in one undo step.</summary>
    internal sealed class SupportRunService
    {
        private readonly UIDocument _uiDocument;
        private readonly SupportSettings _settings;

        public SupportRunService(UIDocument uiDocument, SupportSettings settings)
        {
            _uiDocument = uiDocument;
            _settings = settings;
        }

        public RunReport Run(RunMode mode, IProgressReporter progress)
        {
            SupportRunContext context = CreateContext(progress);
            SupportTargetService targetService = new SupportTargetService(context);
            SupportPlacementService placementService = new SupportPlacementService(context);

            using (TransactionGroup group = new TransactionGroup(context.Document, mode == RunMode.Create ? "Place Supports" : "Update Supports"))
            {
                group.Start();
                try
                {
                    ActivateSymbol(context);
                    if (mode == RunMode.Create)
                        new SupportCreateService(context, targetService, placementService).CreateSupports();
                    else
                        new SupportUpdateService(context, targetService, placementService).UpdateSupports();
                    group.Assimilate();
                }
                catch (OperationCanceledException)
                {
                    context.Report.IsCancelled = true;
                    group.Assimilate();   // keep what was done so far
                }
                catch (Exception)
                {
                    if (group.GetStatus() == TransactionStatus.Started) group.RollBack();
                    throw;
                }
            }
            return context.Report;
        }

        private SupportRunContext CreateContext(IProgressReporter progress)
        {
            Document document = _uiDocument.Document;
            RunReport report = new RunReport();

            FamilySymbol symbol = document.GetElement(_settings.SymbolId) as FamilySymbol;
            if (symbol == null) throw new UserFacingException("Select a family type first.");

            SupportRunContext context = new SupportRunContext();
            context.UiDocument = _uiDocument;
            context.Document = document;
            context.Symbol = symbol;
            context.Settings = _settings;
            context.Report = report;
            context.Progress = progress;

            if (_settings.UseLinkedFile)
            {
                RevitLinkInstance link = document.GetElement(_settings.LinkInstanceId) as RevitLinkInstance;
                Document linkedDocument = link == null ? null : link.GetLinkDocument();
                if (linkedDocument == null) throw new UserFacingException("The selected linked file is not loaded.");

                context.Link = link;
                context.SourceDocument = linkedDocument;
                context.ToHost = link.GetTotalTransform();
            }
            else
            {
                context.SourceDocument = document;
                context.ToHost = Transform.Identity;
            }

            View3D view = FindUsable3DView(document, report);
            SlabProbeService slabProbe = new SlabProbeService(view);
            context.Strategy = SupportStrategy.Create(_settings, document, symbol, slabProbe);   // also checks the family type parameters
            context.LockService = _settings.UseLinkedFile ? null : new AlignmentLockService(document, report);
            return context;
        }

        /// <summary>The slabs are found from a 3D view (visibility rules apply), normally the active one.</summary>
        private static View3D FindUsable3DView(Document document, RunReport report)
        {
            View3D active = document.ActiveView as View3D;
            if (active != null && !active.IsTemplate && !active.IsPerspective) return active;

            View3D fallback = new FilteredElementCollector(document).OfClass(typeof(View3D)).Cast<View3D>()
                .FirstOrDefault(view => !view.IsTemplate && !view.IsPerspective);
            if (fallback == null)
                throw new UserFacingException("Open a 3D view (not perspective) in which the slabs are visible, then run the command again.");

            report.Notes.Add("The active view is not a usable 3D view, so '" + fallback.Name + "' was used to find the slabs.");
            return fallback;
        }

        private static void ActivateSymbol(SupportRunContext context)
        {
            if (context.Symbol.IsActive) return;
            using (Transaction transaction = new Transaction(context.Document, "Activate Family Type"))
            {
                transaction.Start();
                context.Symbol.Activate();
                transaction.Commit();
            }
        }
    }
}
