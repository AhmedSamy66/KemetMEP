using System;
using System.Collections.Generic;

namespace FillParameters.Models
{
    /// <summary>A parsed CSV file: the first record is the header, every other record is a row of cells.</summary>
    internal sealed class CsvTable
    {
        public CsvTable(IList<string> headers, IList<string[]> rows)
        {
            Headers = headers;
            Rows = rows;
        }

        public IList<string> Headers { get; }

        public IList<string[]> Rows { get; }

        /// <summary>Index of the first column with this header (ignoring case and surrounding spaces), or -1.</summary>
        public int IndexOfColumn(string header)
        {
            if (header == null)
            {
                return -1;
            }

            string wanted = header.Trim();
            for (int index = 0; index < Headers.Count; index++)
            {
                if (string.Equals(Headers[index], wanted, StringComparison.OrdinalIgnoreCase))
                {
                    return index;
                }
            }

            return -1;
        }

        /// <summary>Cell text of a row; short rows return an empty string instead of failing.</summary>
        public static string GetCell(string[] row, int columnIndex)
        {
            if (row == null || columnIndex < 0 || columnIndex >= row.Length)
            {
                return string.Empty;
            }

            return row[columnIndex] ?? string.Empty;
        }
    }
}
