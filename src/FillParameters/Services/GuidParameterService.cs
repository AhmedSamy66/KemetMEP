using System.Collections.Generic;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using FillParameters.Helpers;
using FillParameters.Models;
using KemetKit;

namespace FillParameters.Services
{
    /// <summary>"GUID" section: writes the UniqueId of every picked element into a text parameter of that element.</summary>
    internal sealed class GuidParameterService
    {
        private const string PromptSelectElements = "Select elements (drag a rectangle)";
        private const string TransactionName = "Fill GUID";

        public FillReport Fill(UIDocument uiDocument, GuidFillOptions options)
        {
            if (string.IsNullOrWhiteSpace(options.ParameterName))
            {
                throw new UserFacingException("Enter the parameter name for the GUID.");
            }

            Document document = uiDocument.Document;
            IList<Element> pickedElements = uiDocument.Selection.PickElementsByRectangle(PromptSelectElements);
            var report = new FillReport { Title = "GUID", ElementsPicked = pickedElements.Count };

            using (var transaction = new Transaction(document, TransactionName))
            {
                transaction.Start();

                foreach (Element element in pickedElements)
                {
                    Parameter parameter;
                    string issue;
                    if (!ParameterWriter.TryGetWritableParameter(element, options.ParameterName, StorageType.String, out parameter, out issue))
                    {
                        report.AddIssue(issue);
                        continue;
                    }

                    if (parameter.Set(element.UniqueId))
                    {
                        report.ElementsUpdated++;
                        report.ValuesWritten++;
                    }
                    else
                    {
                        report.AddIssue(string.Format("Could not write parameter '{0}'", options.ParameterName));
                    }
                }

                transaction.Commit().ThrowIfNotCommitted();
            }

            return report;
        }
    }
}
