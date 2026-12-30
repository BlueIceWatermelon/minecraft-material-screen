using System;
using System.Collections.Generic;
using System.IO;

namespace MaterialScreen
{
    public sealed class MaterialFileEntry
    {
        public string FullPath { get; set; }
        public string Name { get; set; }
        public DateTime LastWriteTime { get; set; }
    }

    public static class MaterialFileScanner
    {
        /// <summary>Top-level .txt and .csv material lists, newest modification first, then by name.</summary>
        public static List<MaterialFileEntry> FindMaterialFiles(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder))
            {
                throw new ArgumentException("没有选择文件夹。", "folder");
            }

            if (!Directory.Exists(folder))
            {
                throw new DirectoryNotFoundException("找不到这个文件夹，它可能已被移动或删除。请重新选择。");
            }

            List<MaterialFileEntry> entries = new List<MaterialFileEntry>();
            foreach (string path in Directory.EnumerateFiles(folder, "*", SearchOption.TopDirectoryOnly))
            {
                string extension = Path.GetExtension(path);
                if (!string.Equals(extension, ".txt", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(extension, ".csv", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                FileInfo info = new FileInfo(path);
                if (!info.Exists)
                {
                    continue;
                }

                entries.Add(new MaterialFileEntry
                {
                    FullPath = info.FullName,
                    Name = info.Name,
                    LastWriteTime = info.LastWriteTime
                });
            }

            entries.Sort(delegate(MaterialFileEntry left, MaterialFileEntry right)
            {
                int byTime = right.LastWriteTime.CompareTo(left.LastWriteTime);
                if (byTime != 0)
                {
                    return byTime;
                }

                return string.Compare(right.Name, left.Name, StringComparison.OrdinalIgnoreCase);
            });

            return entries;
        }
    }
}
