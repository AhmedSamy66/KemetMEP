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

        public RunReport Run(IProgressReporter progress)
        {
            Document document = _uiDocument.Document;
            RunReport report = new RunReport();

            List<MEPCurve> elements = CollectElements(document);
            HostProbeService hostProbe = new HostProbeService(document, ActiveView3DHelper.GetActiveView3D(document, "the walls"));


            using (TransactionGroup group = new TransactionGroup(document, TransactionGroupName))
            {
                group.Start();
                try
                {
                    // The add-in's own copy of the family, loaded over whatever the project holds (see KemetKit.BuiltInFamilyLoader).
                    FamilySymbol symbol = BuiltInFamilyLoader.LoadIntoProject(document, _request.Settings.FamilyName);
                    CantileverPlacementService placement = new CantileverPlacementService(document, symbol, hostProbe, _request.Settings, report);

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

                        placement.PlaceOn(elements[i]);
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

        /// <summary>The selection at the moment of the run (it may have changed while the window was open).</summary>
        private List<MEPCurve> CollectElements(Document document)
        {
            List<MEPCurve> selected = _uiDocument.Selection.GetElementIds()
                .Select(document.GetElement)
                .Where(MepCurveSizeHelper.IsSupported)
                .Cast<MEPCurve>()
                .ToList();
            if (selected.Count == 0)
                throw new UserFacingException("Select the ducts, pipes or cable trays to support in Revit, then click Place supports again.");
            return selected;
        }

        private static string Describe(Element element)
        {
            string categoryName = element.Category != null ? element.Category.Name : "Element";
            return categoryName + " " + element.Id;
        }
    }
}
