using System;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Hangers.Helpers;
using Hangers.Models;
using Hangers.Services.Strategies;
using KemetKit;

namespace Hangers.Services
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
            // Checked before anything is loaded: a wrong view or link must not leave a reloaded family behind.
            View3D view = ActiveView3DHelper.GetActiveView3D(_uiDocument.Document, "the slabs");
            SupportRunContext context = null;

            using (TransactionGroup group = new TransactionGroup(_uiDocument.Document, mode == RunMode.Create ? "Place Supports" : "Update Supports"))
            {
                group.Start();
                try
                {
                    // The add-in's own copy of the family, loaded over whatever the project holds (see KemetKit.BuiltInFamilyLoader).
                    FamilySymbol symbol = BuiltInFamilyLoader.LoadIntoProject(_uiDocument.Document, _settings.FamilyName);
                    context = CreateContext(symbol, view, progress);
                    SupportTargetService targetService = new SupportTargetService(context);
                    SupportPlacementService placementService = new SupportPlacementService(context);

                    if (mode == RunMode.Create)
                        new SupportCreateService(context, targetService, placementService).CreateSupports();
                    else
                        new SupportUpdateService(context, targetService, placementService).UpdateSupports();
                    group.Assimilate();
                }
                catch (OperationCanceledException)
                {
                    if (context == null) throw;   // cancelled before any work: nothing to keep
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

        private SupportRunContext CreateContext(FamilySymbol symbol, View3D view, IProgressReporter progress)
        {
            Document document = _uiDocument.Document;
            RunReport report = new RunReport();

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

            SlabProbeService slabProbe = new SlabProbeService(document, view);
            context.SlabProbe = slabProbe;
            context.Strategy = SupportStrategy.Create(_settings, document, symbol, slabProbe);   // also checks the family parameters
            context.LockService = _settings.UseLinkedFile ? null : new AlignmentLockService(document, report);
            return context;
        }
    }
}
