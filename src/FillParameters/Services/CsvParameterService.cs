using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using FillParameters.Helpers;
using FillParameters.Models;
using KemetKit;

namespace FillParameters.Services
{
    /// <summary>
    /// "CSV" section: for each selected element, finds its row in the CSV file by the Element ID column
    /// and writes the other selected columns into the instance parameters named like the column headers.
    /// </summary>
    internal sealed class CsvParameterService
    {
        private const string PromptSelectElements = "Select the elements to fill from the CSV file (drag a rectangle)";
        private const string TransactionName = "Fill Parameters From CSV";

        public FillReport Fill(UIDocument uiDocument, CsvFillOptions options, bool useCurrentSelection)
        {
            if (options.ParameterColumns == null || options.ParameterColumns.Count == 0)
            {
                throw new UserFacingException("Tick at least one parameter column.");
            }

            CsvTable table = CsvTableReader.ReadFile(options.FilePath);

            int idColumnIndex = table.IndexOfColumn(options.IdColumn);
            if (idColumnIndex < 0)
            {
                throw new UserFacingException(string.Format("The column '{0}' is not in the CSV file (did the file change? press Reload).", options.IdColumn));
            }

            var report = new FillReport { Title = "CSV" };
            Dictionary<string, string[]> rowsByKey = IndexRows(table, idColumnIndex, report);
            List<KeyValuePair<string, int>> columns = ResolveColumns(table, options.ParameterColumns, report);

            Document document = uiDocument.Document;
            IList<Element> elements = useCurrentSelection
                ? GetCurrentSelection(uiDocument)
                : uiDocument.Selection.PickElementsByRectangle(PromptSelectElements);
            report.ElementsPicked = elements.Count;

            var matchedKeys = new HashSet<string>();

            using (var transaction = new Transaction(document, TransactionName))
            {
                transaction.Start();

                foreach (Element element in elements)
                {
                    string key;
                    string[] row = FindRow(rowsByKey, element, out key);
                    if (row == null)
                    {
                        report.AddIssue("Element has no row in the CSV file");
                        continue;
                    }

                    matchedKeys.Add(key);
                    int written = WriteRow(element, row, columns, options.SkipEmptyValues, report);
                    if (written > 0)
                    {
                        report.ElementsUpdated++;
                        report.ValuesWritten += written;
                    }
                }

                transaction.Commit().ThrowIfNotCommitted();
            }

            int unusedRows = rowsByKey.Count - matchedKeys.Count;
            if (unusedRows > 0)
            {
                report.AddNote(string.Format("{0} CSV row(s) do not belong to the selected elements.", unusedRows));
            }

            return report;
        }

        private static IList<Element> GetCurrentSelection(UIDocument uiDocument)
        {
            Document document = uiDocument.Document;
            List<Element> selected = uiDocument.Selection.GetElementIds()
                .Select(id => document.GetElement(id))
                .Where(element => element != null)
                .ToList();

            if (selected.Count == 0)
            {
                throw new UserFacingException("Nothing is selected in Revit. Select the elements first, or use \"Pick Elements & Fill\".");
            }

            return selected;
        }

        private static Dictionary<string, string[]> IndexRows(CsvTable table, int idColumnIndex, FillReport report)
        {
            var rowsByKey = new Dictionary<string, string[]>();
            int duplicates = 0;

            foreach (string[] row in table.Rows)
            {
                string key = NormalizeKey(CsvTable.GetCell(row, idColumnIndex));
                if (key.Length == 0)
                {
                    continue;
                }

                if (rowsByKey.ContainsKey(key))
                {
                    duplicates++;
                    continue; // the first row of an id wins
                }

                rowsByKey.Add(key, row);
            }

            if (duplicates > 0)
            {
                report.AddNote(string.Format("{0} duplicate id(s) in the CSV file: the first row of each id was used.", duplicates));
            }

            return rowsByKey;
        }

        /// <summary>Pairs each requested header with its column index; headers missing from the file are reported once.</summary>
        private static List<KeyValuePair<string, int>> ResolveColumns(CsvTable table, IList<string> requestedColumns, FillReport report)
        {
            var columns = new List<KeyValuePair<string, int>>();
            foreach (string header in requestedColumns)
            {
                int index = table.IndexOfColumn(header);
                if (index < 0)
                {
                    report.AddIssue(string.Format("Column '{0}' is not in the CSV file", header));
                    continue;
                }

                columns.Add(new KeyValuePair<string, int>(header, index));
            }

            return columns;
        }

        /// <summary>Matches by ElementId first, then by UniqueId (the GUID section writes UniqueIds, so both work).</summary>
        private static string[] FindRow(Dictionary<string, string[]> rowsByKey, Element element, out string key)
        {
            string[] row;

            key = element.Id.GetIdValue().ToString(CultureInfo.InvariantCulture);
            if (rowsByKey.TryGetValue(key, out row))
            {
                return row;
            }

            key = NormalizeKey(element.UniqueId);
            if (rowsByKey.TryGetValue(key, out row))
            {
                return row;
            }

            return null;
        }

        private static int WriteRow(Element element, string[] row, List<KeyValuePair<string, int>> columns, bool skipEmptyValues, FillReport report)
        {
            int written = 0;

            foreach (KeyValuePair<string, int> column in columns)
            {
                string text = CsvTable.GetCell(row, column.Value);
                if (skipEmptyValues && string.IsNullOrWhiteSpace(text))
                {
                    continue;
                }

                Parameter parameter;
                string issue;
                if (!ParameterWriter.TryGetWritableParameter(element, column.Key, null, out parameter, out issue))
                {
                    report.AddIssue(issue);
                    continue;
                }

                if (ParameterWriter.TrySetFromText(parameter, text, out issue))
                {
                    written++;
                }
                else
                {
                    report.AddIssue(issue);
                }
            }

            return written;
        }

        /// <summary>Numbers are compared as numbers ("0123" = "123"), anything else (a UniqueId) as lower-case text.</summary>
        private static string NormalizeKey(string raw)
        {
            string trimmed = raw == null ? string.Empty : raw.Trim();

            long number;
            if (long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
            {
                return number.ToString(CultureInfo.InvariantCulture);
            }

            return trimmed.ToLowerInvariant();
        }
    }
}
