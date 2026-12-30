using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace MaterialScreen
{
    /// <summary>Raised when a selected TXT is readable but is not a material list we understand.</summary>
    public sealed class MaterialListParseException : Exception
    {
        public MaterialListParseException(string message) : base(message)
        {
        }
    }

    /// <summary>Reads the pipe-delimited table written by Litematica's material-list exporter.</summary>
    public static class MaterialListParser
    {
        public static ParsedMaterialList ParseFile(string path)
        {
            string[] lines = File.ReadAllLines(path, new UTF8Encoding(false));
            return ParseLines(lines, Path.GetFileNameWithoutExtension(path));
        }

        public static ParsedMaterialList ParseLines(IEnumerable<string> lines, string fallbackTitle)
        {
            if (lines == null)
            {
                throw new ArgumentNullException("lines");
            }

            List<string> allLines = new List<string>(lines);
            ParsedMaterialList result = new ParsedMaterialList();
            result.Title = ExtractTitle(allLines, fallbackTitle ?? string.Empty);

            // Item names are unique in normal exports. Aggregating repeated names keeps the
            // list and the saved queue identity stable even if an export repeats an entry.
            Dictionary<string, int> indexByName = new Dictionary<string, int>(StringComparer.Ordinal);

            foreach (string rawLine in allLines)
            {
                string line = rawLine == null ? string.Empty : rawLine.Trim();
                if (line.Length < 2 || line[0] != '|')
                {
                    continue;
                }

                string[] cells = line.Trim('|').Split('|');
                if (cells.Length < 2)
                {
                    continue;
                }

                string name = cells[0].Trim();
                long total;
                if (name.Length == 0 || !TryParseCount(cells[1], out total))
                {
                    continue;
                }

                int existingIndex;
                if (indexByName.TryGetValue(name, out existingIndex))
                {
                    MaterialItem existing = result.Items[existingIndex];
                    existing.Total = checked(existing.Total + total);
                }
                else
                {
                    indexByName.Add(name, result.Items.Count);
                    result.Items.Add(new MaterialItem(name, total));
                }
            }

            if (result.Items.Count == 0)
            {
                throw new MaterialListParseException(
                    "没有找到可识别的材料行。请确认这是 Litematica 导出的材料列表 TXT。");
            }

            return result;
        }

        private static bool TryParseCount(string cell, out long value)
        {
            value = 0;
            if (cell == null)
            {
                return false;
            }

            string text = cell.Trim();
            if (text.Length == 0)
            {
                return false;
            }

            StringBuilder digits = new StringBuilder(text.Length);
            foreach (char ch in text)
            {
                if (ch >= '0' && ch <= '9')
                {
                    digits.Append(ch);
                }
                else if (ch == ',' || ch == '，' || ch == ' ' || ch == '\u00A0' || ch == '\'')
                {
                    // Accept thousands separators and grouping spaces.
                }
                else
                {
                    return false;
                }
            }

            return digits.Length > 0 &&
                   long.TryParse(digits.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }

        private static string ExtractTitle(List<string> lines, string fallback)
        {
            foreach (string rawLine in lines)
            {
                if (rawLine == null)
                {
                    continue;
                }

                if (rawLine.IndexOf("材料列表", StringComparison.Ordinal) < 0)
                {
                    continue;
                }

                string title = rawLine.Trim().Trim('|', '+', ' ').Trim();
                string quoted = ExtractQuotedPart(title);
                if (!string.IsNullOrWhiteSpace(quoted))
                {
                    return quoted;
                }

                if (!string.IsNullOrWhiteSpace(title))
                {
                    return title;
                }
            }

            return fallback;
        }

        private static string ExtractQuotedPart(string text)
        {
            string[][] pairs = new string[][]
            {
                new string[] { "'", "'" },
                new string[] { "\"", "\"" },
                new string[] { "‘", "’" },
                new string[] { "“", "”" },
                new string[] { "「", "」" }
            };

            foreach (string[] pair in pairs)
            {
                int start = text.IndexOf(pair[0], StringComparison.Ordinal);
                if (start < 0)
                {
                    continue;
                }

                int end = text.LastIndexOf(pair[1], StringComparison.Ordinal);
                if (end > start + pair[0].Length)
                {
                    string inner = text.Substring(start + pair[0].Length, end - start - pair[0].Length).Trim();
                    if (inner.Length > 0)
                    {
                        return inner;
                    }
                }
            }

            return null;
        }
    }
}
