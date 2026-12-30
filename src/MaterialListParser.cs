using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace MaterialScreen
{
    /// <summary>Raised when a selected TXT/CSV is readable but is not a material list we understand.</summary>
    public sealed class MaterialListParseException : Exception
    {
        public MaterialListParseException(string message) : base(message)
        {
        }
    }

    /// <summary>Reads Litematica material lists exported as a pipe table (.txt) or CSV (.csv).</summary>
    public static class MaterialListParser
    {
        public static ParsedMaterialList ParseFile(string path)
        {
            string[] lines = File.ReadAllLines(path, new UTF8Encoding(false));
            // TXT exports usually carry a projection title in their header; CSV exports do not,
            // so the full file name (including extension) is the useful fallback.
            return ParseLines(lines, Path.GetFileName(path));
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

            ParsePipeTable(allLines, result, indexByName);
            if (result.Items.Count == 0)
            {
                ParseCsvTable(allLines, result, indexByName);
            }

            if (result.Items.Count == 0)
            {
                throw new MaterialListParseException(
                    "没有找到可识别的材料行。请确认这是 Litematica 导出的 TXT 或 CSV 材料列表。");
            }

            return result;
        }

        private static void ParsePipeTable(
            List<string> lines,
            ParsedMaterialList result,
            Dictionary<string, int> indexByName)
        {
            foreach (string rawLine in lines)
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

                AddItem(result, indexByName, name, total);
            }
        }

        private static void ParseCsvTable(
            List<string> lines,
            ParsedMaterialList result,
            Dictionary<string, int> indexByName)
        {
            bool headerChecked = false;
            int itemColumn = 0;
            int totalColumn = 1;

            foreach (string rawLine in lines)
            {
                string line = rawLine == null ? string.Empty : rawLine.Trim();
                if (line.Length == 0)
                {
                    continue;
                }

                List<string> fields;
                if (!TryParseCsvLine(line, out fields) || fields.Count < 2)
                {
                    continue;
                }

                string first = fields[0].Trim();
                if (!headerChecked)
                {
                    headerChecked = true;
                    int foundItem = FindColumn(fields, "Item", "物品", "物品名称", "材料", "材料名称");
                    int foundTotal = FindColumn(fields, "Total", "需求总数", "总数", "需求数量");
                    if (foundItem >= 0 && foundTotal >= 0)
                    {
                        itemColumn = foundItem;
                        totalColumn = foundTotal;
                        continue;
                    }
                }

                if (string.Equals(first, "Item", StringComparison.OrdinalIgnoreCase) || first == "物品")
                {
                    continue;
                }

                if (itemColumn >= fields.Count || totalColumn >= fields.Count)
                {
                    continue;
                }

                string name = fields[itemColumn].Trim();
                long total;
                if (name.Length == 0 || !TryParseCount(fields[totalColumn], out total))
                {
                    continue;
                }

                AddItem(result, indexByName, name, total);
            }
        }

        private static bool TryParseCsvLine(string line, out List<string> fields)
        {
            fields = new List<string>();
            if (line == null)
            {
                return false;
            }

            StringBuilder current = new StringBuilder();
            bool inQuotes = false;
            for (int i = 0; i < line.Length; i++)
            {
                char ch = line[i];
                if (inQuotes)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"')
                        {
                            current.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        current.Append(ch);
                    }
                }
                else if (ch == '"')
                {
                    inQuotes = true;
                }
                else if (ch == ',')
                {
                    fields.Add(current.ToString());
                    current.Length = 0;
                }
                else
                {
                    current.Append(ch);
                }
            }

            fields.Add(current.ToString());
            return !inQuotes;
        }

        private static int FindColumn(List<string> fields, params string[] names)
        {
            for (int i = 0; i < fields.Count; i++)
            {
                string value = fields[i] == null ? string.Empty : fields[i].Trim();
                foreach (string name in names)
                {
                    if (string.Equals(value, name, StringComparison.OrdinalIgnoreCase))
                    {
                        return i;
                    }
                }
            }

            return -1;
        }

        private static void AddItem(
            ParsedMaterialList result,
            Dictionary<string, int> indexByName,
            string name,
            long total)
        {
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
