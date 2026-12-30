using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace MaterialScreen
{
    /// <summary>Creates the normal Windows .lnk shortcut through the built-in WScript.Shell COM object.</summary>
    public static class DesktopShortcut
    {
        public const string DefaultShortcutFileName = "材料小屏.lnk";
        public const string DefaultDescription = "材料小屏 - Litematica 材料队列";

        public static string GetDefaultShortcutPath()
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (string.IsNullOrWhiteSpace(desktop))
            {
                desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            }

            return string.IsNullOrWhiteSpace(desktop)
                ? null
                : Path.Combine(desktop, DefaultShortcutFileName);
        }

        /// <summary>
        /// Returns true when the shortcut is ready. An existing shortcut is left untouched,
        /// which makes repeated launches and a user-deleted shortcut both safe.
        /// </summary>
        public static bool EnsureExists(
            string shortcutPath,
            string targetExePath,
            string description,
            out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(shortcutPath))
            {
                error = "没有找到当前用户的桌面目录。";
                return false;
            }

            try
            {
                if (File.Exists(shortcutPath))
                {
                    return true;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }

            return TryCreateShortcut(shortcutPath, targetExePath, description, out error);
        }

        public static bool TryCreateShortcut(
            string shortcutPath,
            string targetExePath,
            string description,
            out string error)
        {
            error = null;
            object shell = null;
            object shortcut = null;
            try
            {
                if (string.IsNullOrWhiteSpace(shortcutPath))
                {
                    error = "快捷方式路径为空。";
                    return false;
                }

                if (string.IsNullOrWhiteSpace(targetExePath))
                {
                    error = "找不到程序文件。";
                    return false;
                }

                string fullTarget = Path.GetFullPath(targetExePath);
                if (!File.Exists(fullTarget))
                {
                    error = "找不到程序文件：" + fullTarget;
                    return false;
                }

                string shortcutDirectory = Path.GetDirectoryName(shortcutPath);
                if (string.IsNullOrEmpty(shortcutDirectory) || !Directory.Exists(shortcutDirectory))
                {
                    error = "目标文件夹不存在，无法创建快捷方式。";
                    return false;
                }

                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null)
                {
                    error = "当前系统不支持 WScript.Shell，无法创建快捷方式。";
                    return false;
                }

                shell = Activator.CreateInstance(shellType);
                shortcut = shellType.InvokeMember(
                    "CreateShortcut",
                    BindingFlags.InvokeMethod,
                    null,
                    shell,
                    new object[] { shortcutPath });
                Type shortcutType = shortcut.GetType();
                shortcutType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { fullTarget });
                shortcutType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut,
                    new object[] { Path.GetDirectoryName(fullTarget) ?? string.Empty });
                shortcutType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut,
                    new object[] { string.IsNullOrWhiteSpace(description) ? DefaultDescription : description });
                shortcutType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut,
                    new object[] { fullTarget + ",0" });
                shortcutType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);

                if (!File.Exists(shortcutPath))
                {
                    error = "快捷方式文件没有生成成功。";
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            finally
            {
                if (shortcut != null && Marshal.IsComObject(shortcut))
                {
                    Marshal.FinalReleaseComObject(shortcut);
                }

                if (shell != null && Marshal.IsComObject(shell))
                {
                    Marshal.FinalReleaseComObject(shell);
                }
            }
        }
    }
}
