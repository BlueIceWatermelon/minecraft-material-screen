using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace MaterialScreen
{
    /// <summary>Pure list rules: 64-per-stack formatting and the click-to-requeue-at-tail behaviour.</summary>
    public static class MaterialQueue
    {
        public const long ItemsPerStack = 64;

        public static string FormatStacks(long total)
        {
            if (total <= 0)
            {
                return "0";
            }

            long fullStacks = total / ItemsPerStack;
            long remainder = total % ItemsPerStack;
            if (fullStacks == 0)
            {
                return total.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            if (remainder == 0)
            {
                return fullStacks.ToString(System.Globalization.CultureInfo.InvariantCulture) + "x64";
            }

            return fullStacks.ToString(System.Globalization.CultureInfo.InvariantCulture) + "x64+" +
                   remainder.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Restores the saved active order, drops items that vanished from the TXT, and appends
        /// newly exported items after the active queue. Quantities always come from the freshly
        /// parsed file. Ignored names are excluded from the active queue and rebuilt separately.
        /// </summary>
        public static ObservableCollection<MaterialRow> BuildRows(ParsedMaterialList parsed, FileProgress saved)
        {
            ObservableCollection<MaterialRow> ignoredRows;
            return BuildQueues(parsed, saved, out ignoredRows);
        }

        public static ObservableCollection<MaterialRow> BuildQueues(
            ParsedMaterialList parsed,
            FileProgress saved,
            out ObservableCollection<MaterialRow> ignoredRows)
        {
            if (parsed == null)
            {
                throw new ArgumentNullException("parsed");
            }

            ObservableCollection<MaterialRow> rows = new ObservableCollection<MaterialRow>();
            ignoredRows = new ObservableCollection<MaterialRow>();
            Dictionary<string, MaterialItem> remaining = new Dictionary<string, MaterialItem>(StringComparer.Ordinal);
            foreach (MaterialItem item in parsed.Items)
            {
                remaining[item.Name] = item;
            }

            HashSet<string> checkedNames = ReadNames(saved == null ? null : saved.Checked);
            HashSet<string> ignoredNames = ReadNames(saved == null ? null : saved.Ignored);

            HashSet<string> seenIgnored = new HashSet<string>(StringComparer.Ordinal);
            if (saved != null && saved.Ignored != null)
            {
                foreach (string ignoredName in saved.Ignored)
                {
                    if (string.IsNullOrEmpty(ignoredName) || !seenIgnored.Add(ignoredName))
                    {
                        continue;
                    }

                    MaterialItem item;
                    if (remaining.TryGetValue(ignoredName, out item))
                    {
                        ignoredRows.Add(new MaterialRow(item.Name, item.Total, false));
                    }
                }
            }

            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            if (saved != null && saved.Queue != null)
            {
                foreach (string queuedName in saved.Queue)
                {
                    if (string.IsNullOrEmpty(queuedName) || seen.Contains(queuedName) ||
                        ignoredNames.Contains(queuedName))
                    {
                        continue;
                    }

                    MaterialItem item;
                    if (remaining.TryGetValue(queuedName, out item))
                    {
                        seen.Add(queuedName);
                        remaining.Remove(queuedName);
                        rows.Add(new MaterialRow(item.Name, item.Total, checkedNames.Contains(item.Name)));
                    }
                }
            }

            foreach (MaterialItem item in parsed.Items)
            {
                if (seen.Contains(item.Name) || ignoredNames.Contains(item.Name))
                {
                    continue;
                }

                seen.Add(item.Name);
                remaining.Remove(item.Name);
                rows.Add(new MaterialRow(item.Name, item.Total, checkedNames.Contains(item.Name)));
            }

            return rows;
        }

        private static HashSet<string> ReadNames(List<string> names)
        {
            HashSet<string> set = new HashSet<string>(StringComparer.Ordinal);
            if (names == null)
            {
                return set;
            }

            foreach (string name in names)
            {
                if (!string.IsNullOrEmpty(name))
                {
                    set.Add(name);
                }
            }

            return set;
        }

        /// <summary>
        /// Toggling always re-queues the clicked element at the absolute tail: a newly checked
        /// element joins behind everything, and unchecking an old element also puts it at the tail.
        /// </summary>
        public static void ToggleAndMoveToEnd(ObservableCollection<MaterialRow> rows, MaterialRow row)
        {
            if (rows == null || row == null)
            {
                return;
            }

            int oldIndex = rows.IndexOf(row);
            if (oldIndex < 0)
            {
                return;
            }

            row.IsChecked = !row.IsChecked;
            int tailIndex = rows.Count - 1;
            if (oldIndex != tailIndex)
            {
                rows.Move(oldIndex, tailIndex);
            }
        }

        public static bool MatchesSourceOrder(ObservableCollection<MaterialRow> rows, ParsedMaterialList parsed)
        {
            if (rows == null || parsed == null || rows.Count != parsed.Items.Count)
            {
                return false;
            }

            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].IsChecked || !string.Equals(rows[i].Name, parsed.Items[i].Name, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        public static bool MatchesSourceState(
            ObservableCollection<MaterialRow> rows,
            ObservableCollection<MaterialRow> ignoredRows,
            ParsedMaterialList parsed)
        {
            return (ignoredRows == null || ignoredRows.Count == 0) && MatchesSourceOrder(rows, parsed);
        }

        /// <summary>Moves an active row into the ignore queue and clears any completed mark.</summary>
        public static bool IgnoreRow(
            ObservableCollection<MaterialRow> rows,
            ObservableCollection<MaterialRow> ignoredRows,
            MaterialRow row)
        {
            if (rows == null || ignoredRows == null || row == null)
            {
                return false;
            }

            int index = rows.IndexOf(row);
            if (index < 0)
            {
                return false;
            }

            rows.RemoveAt(index);
            row.IsChecked = false;
            if (!ignoredRows.Contains(row))
            {
                ignoredRows.Add(row);
            }

            return true;
        }

        /// <summary>
        /// Restores an ignored row at the absolute tail of the main queue. asChecked=true is the
        /// ignore-list circle action (completed and shadowed); false is "取消忽略" (normal row).
        /// </summary>
        public static bool RestoreIgnoredRow(
            ObservableCollection<MaterialRow> ignoredRows,
            ObservableCollection<MaterialRow> rows,
            MaterialRow row,
            bool asChecked)
        {
            if (ignoredRows == null || rows == null || row == null)
            {
                return false;
            }

            int index = ignoredRows.IndexOf(row);
            if (index < 0)
            {
                return false;
            }

            ignoredRows.RemoveAt(index);
            rows.Add(new MaterialRow(row.Name, row.Total, asChecked));
            return true;
        }

        /// <summary>
        /// Stable descending sort by required total for both visible queues. In the main queue
        /// unchecked rows come first, followed by the checked rows at the tail; each group is
        /// sorted descending and equal totals keep their existing relative order.
        /// </summary>
        public static void SortByTotalDescending(
            ObservableCollection<MaterialRow> rows,
            ObservableCollection<MaterialRow> ignoredRows)
        {
            if (rows != null)
            {
                List<MaterialRow> orderedActive = rows
                    .Where(row => !row.IsChecked)
                    .OrderByDescending(row => row.Total)
                    .Concat(rows.Where(row => row.IsChecked).OrderByDescending(row => row.Total))
                    .ToList();
                ReplaceOrder(rows, orderedActive);
            }

            if (ignoredRows != null)
            {
                List<MaterialRow> orderedIgnored = ignoredRows
                    .OrderByDescending(row => row.Total)
                    .ToList();
                ReplaceOrder(ignoredRows, orderedIgnored);
            }
        }

        private static void ReplaceOrder(ObservableCollection<MaterialRow> target, List<MaterialRow> ordered)
        {
            if (target.Count == ordered.Count)
            {
                bool identical = true;
                for (int i = 0; i < target.Count; i++)
                {
                    if (!ReferenceEquals(target[i], ordered[i]))
                    {
                        identical = false;
                        break;
                    }
                }

                if (identical)
                {
                    return;
                }
            }

            target.Clear();
            foreach (MaterialRow row in ordered)
            {
                target.Add(row);
            }
        }

        public static ObservableCollection<MaterialRow> BuildFreshRows(ParsedMaterialList parsed)
        {
            return BuildRows(parsed, null);
        }
    }
}
