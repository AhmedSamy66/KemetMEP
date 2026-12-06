using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using FillParameters.Models;

namespace FillParameters.Services
{
    /// <summary>
    /// Reads the CSV files Excel produces: comma / semicolon / tab separated (detected from the header line),
    /// quoted cells with "" escapes and line breaks inside cells, UTF-8 (with or without BOM), UTF-16 or the
    /// Windows ANSI code page (the Arabic "CSV (Comma delimited)" format).
    /// </summary>
    internal static class CsvTableReader
    {
        private static readonly char[] CandidateDelimiters = { ',', ';', '\t', '|' };

        public static CsvTable ReadFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new FillParametersException("Select a CSV file first.");
            }

            if (!File.Exists(filePath))
            {
                throw new FillParametersException(string.Format("The CSV file was not found: {0}", filePath));
            }

            byte[] bytes;
            try
            {
                // FileShare.ReadWrite lets us read a file that is still open in Excel.
                using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var buffer = new MemoryStream())
                {
                    stream.CopyTo(buffer);
                    bytes = buffer.ToArray();
                }
            }
            catch (IOException ex)
            {
                throw new FillParametersException("The CSV file could not be read: " + ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new FillParametersException("The CSV file could not be read: " + ex.Message);
            }

            return Parse(Decode(bytes));
        }

        public static CsvTable Parse(string text)
        {
            if (text == null)
            {
                throw new ArgumentNullException("text");
            }

            int start = 0;
            char? delimiterFromHint = null;

            // Excel can write a first line "sep=;" that names the delimiter.
            if (text.StartsWith("sep=", StringComparison.OrdinalIgnoreCase) && text.Length > 4)
            {
                delimiterFromHint = text[4];
                int lineEnd = text.IndexOf('\n');
                start = lineEnd < 0 ? text.Length : lineEnd + 1;
            }

            while (start < text.Length && (text[start] == '\r' || text[start] == '\n'))
            {
                start++;
            }

            char delimiter = delimiterFromHint ?? DetectDelimiter(text, start);
            List<string[]> records = ReadRecords(text, start, delimiter);

            if (records.Count == 0)
            {
                throw new FillParametersException("The CSV file is empty.");
            }

            List<string> headers = records[0].Select(header => header.Trim().Trim('\uFEFF')).ToList();
            records.RemoveAt(0);
            return new CsvTable(headers, records);
        }

        private static string Decode(byte[] bytes)
        {
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            }

            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            {
                return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
            }

            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            {
                return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
            }

            try
            {
                // Strict UTF-8 first; text saved in the ANSI code page is not valid UTF-8 and falls through.
                return new UTF8Encoding(false, true).GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                return GetAnsiEncoding().GetString(bytes);
            }
        }

        private static Encoding GetAnsiEncoding()
        {
#if NETFRAMEWORK
            return Encoding.Default;
#else
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage);
#endif
        }

        private static char DetectDelimiter(string text, int start)
        {
            int[] counts = new int[CandidateDelimiters.Length];
            bool inQuotes = false;

            for (int index = start; index < text.Length; index++)
            {
                char c = text[index];
                if (c == '"')
                {
                    inQuotes = !inQuotes;
                    continue;
                }

                if (inQuotes)
                {
                    continue;
                }

                if (c == '\r' || c == '\n')
                {
                    break;
                }

                for (int k = 0; k < CandidateDelimiters.Length; k++)
                {
                    if (c == CandidateDelimiters[k])
                    {
                        counts[k]++;
                    }
                }
            }

            int best = 0;
            for (int k = 1; k < counts.Length; k++)
            {
                if (counts[k] > counts[best])
                {
                    best = k;
                }
            }

            return counts[best] > 0 ? CandidateDelimiters[best] : ',';
        }

        private static List<string[]> ReadRecords(string text, int start, char delimiter)
        {
            var records = new List<string[]>();
            var fields = new List<string>();
            var field = new StringBuilder();
            bool inQuotes = false;
            int index = start;

            while (index < text.Length)
            {
                char c = text[index];

                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (index + 1 < text.Length && text[index + 1] == '"')
                        {
                            field.Append('"');
                            index += 2;
                            continue;
                        }

                        inQuotes = false;
                        index++;
                        continue;
                    }

                    field.Append(c);
                    index++;
                    continue;
                }

                if (c == '"')
                {
                    inQuotes = true;
                }
                else if (c == delimiter)
                {
                    fields.Add(field.ToString());
                    field.Clear();
                }
                else if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
                    {
                        index++;
                    }

                    EndRecord(records, fields, field);
                }
                else
                {
                    field.Append(c);
                }

                index++;
            }

            if (field.Length > 0 || fields.Count > 0)
            {
                EndRecord(records, fields, field);
            }

            return records;
        }

        private static void EndRecord(List<string[]> records, List<string> fields, StringBuilder field)
        {
            fields.Add(field.ToString());
            field.Clear();

            // Blank lines and lines of only separators (Excel pads exports like that) are not records.
            if (fields.Any(cell => !string.IsNullOrWhiteSpace(cell)))
            {
                records.Add(fields.ToArray());
            }

            fields.Clear();
        }
    }
}
