using System.Collections.Generic;

namespace FillParameters.Models
{
    /// <summary>Inputs of the "CSV" section.</summary>
    internal sealed class CsvFillOptions
    {
        public string FilePath { get; set; }

        /// <summary>Header of the column that holds the Revit ElementId (or UniqueId) of each row.</summary>
        public string IdColumn { get; set; }

        /// <summary>Headers of the columns to write; each header is the name of an instance parameter.</summary>
        public IList<string> ParameterColumns { get; set; } = new List<string>();

        /// <summary>When true an empty cell leaves the existing parameter value untouched.</summary>
        public bool SkipEmptyValues { get; set; } = true;
    }
}
