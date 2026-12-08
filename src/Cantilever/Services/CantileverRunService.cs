using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cantilever.Helpers;
using Cantilever.Models;
using KemetKit;

namespace Cantilever.Services
{
    /// <summary>Entry point of the work: checks the request, collects the elements and places their supports in one undo step.</summary>
    internal sealed class CantileverRunService
    {
        private const string TransactionGroupName = "Cantilever";

        private readonly UIDocument _uiDocument;
        private readonly RunRequest _request;

        public CantileverRunService(UIDocument uiDocument, RunRequest request)
        {
            _uiDocument = uiDocument;
            _request = request;
        }

        /// <param name="progress">Null for a run without the progress window (one picked element).</param>
        public RunReport Run(IProgressReporter progress)
        {
            Document document = _uiDocument.Document;
            RunReport report = new RunReport();

            FamilySymbol symbol = document.GetElement(_request.Settings.SymbolId) as FamilySymbol;
            if (symbol == null) throw new UserFacingException("The chosen family type is no longer in the project. Close the window and open it again.");

            List<MEPCurve> elements = CollectElements(document);
            WallProbeService wallProbe = new WallProbeService(document, FindUsable3DView(document, report));

            WallTarget pickedWall = null;
            if (_request.Mode == RunMode.PickedWallAndElement)
            {
                pickedWall = _request.PickedWall;
                if (pickedWall == null || !wallProbe.CanResolve(pickedWall))
                    throw new UserFacingException("The picked wall is no longer in the model, or its link is not loaded. Pick the wall again.");
            }

            CantileverPlacementService placement = new CantileverPlacementService(document, symbol, wallProbe, _request.Settings, report);

            using (TransactionGroup group = new TransactionGroup(document, TransactionGroupName))
            {
                group.Start();
                try
                {
                    ActivateSymbol(document, symbol);
                    for (int i = 0; i < elements.Count; i++)
                    {
                        if (progress != null)
                        {
                            if (progress.IsCancelled)
                            {
                                report.IsCancelled = true;   // keep what was done so far
                                break;
                            }
                            progress.Report(i, elements.Count, Describe(elements[i]));
                        }

                        placement.PlaceOn(elements[i], pickedWall);
                    }

                    if (progress != null && !report.IsCancelled) progress.Report(elements.Count, elements.Count, string.Empty);
                    group.Assimilate();
                }
                catch (Exception)
                {
                    if (group.GetStatus() == TransactionStatus.Started) group.RollBack();
                    throw;
                }
            }
            return report;
        }

        /// <summary>The selection at the moment of the run (it may have changed while the window was open), or the picked element.</summary>
        private List<MEPCurve> CollectElements(Document document)
        {
            if (_request.Mode == RunMode.PickedWallAndElement)
            {
                MEPCurve picked = _request.PickedElementId == null ? null : document.GetElement(_request.PickedElementId) as MEPCurve;
                if (picked == null || !MepCurveSizeHelper.IsSupported(picked))
                    throw new UserFacingException("The picked element is no longer in the model. Pick the element again.");
                return new List<MEPCurve> { picked };
            }

            List<MEPCurve> selected = _uiDocument.Selection.GetElementIds()
                .Select(document.GetElement)
                .Where(MepCurveSizeHelper.IsSupported)
                .Cast<MEPCurve>()
                .ToList();
            if (selected.Count == 0)
                throw new UserFacingException("Select the ducts, pipes or cable trays to support in Revit, then click Place supports again.");
            return selected;
        }

        /// <summary>The walls are found from a 3D view (visibility rules apply), normally the active one.</summary>
        private static View3D FindUsable3DView(Document document, RunReport report)
        {
            View3D active = document.ActiveView as View3D;
            if (active != null && !active.IsTemplate && !active.IsPerspective) return active;

            View3D fallback = new FilteredElementCollector(document).OfClass(typeof(View3D)).Cast<View3D>()
                .FirstOrDefault(view => !view.IsTemplate && !view.IsPerspective);
            if (fallback == null)
                throw new UserFacingException("Open a 3D view (not perspective) in which the walls are visible, then try again.");

            report.Notes.Add("The active view is not a usable 3D view, so '" + fallback.Name + "' was used to find the walls.");
            return fallback;
        }

        private static void ActivateSymbol(Document document, FamilySymbol symbol)
        {
            if (symbol.IsActive) return;
            using (Transaction transaction = new Transaction(document, "Activate Family Type"))
            {
                transaction.Start();
                symbol.Activate();
                transaction.Commit();
            }
        }

        private static string Describe(Element element)
        {
            string categoryName = element.Category != null ? element.Category.Name : "Element";
            return categoryName + " " + element.Id;
        }
    }
}
