using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Interop;
using System.Windows.Threading;

namespace MaterialScreen
{
    public sealed partial class MainWindow
    {
        private const int PinHotkeyId = 0x4D53;
        private static readonly string[] ThemeBackgroundKeys = new string[]
        {
            "UiCanvasBrush", "UiSurfaceBrush", "UiCardBrush", "UiNavTrackBrush", "UiNavBadgeBrush",
            "UiAccentSoftBrush", "UiSecondaryFillBrush", "UiPaleTrackBrush",
            "UiIgnoredSurfaceBrush", "UiIgnoredSoftBrush", "UiErrorSoftBrush", "UiPrimaryFillBrush",
            "UiPrimaryHoverBrush", "UiPrimaryPressedBrush", "UiSecondaryHoverBrush",
            "UiSecondaryPressedBrush", "UiSelectorHoverBrush", "UiSelectorPressedBrush",
            "UiPopupHoverBrush", "UiPopupPressedBrush", "UiFocusFillBrush", "UiNavHoverBrush",
            "UiIgnoreHoverBrush", "UiIgnorePressedBrush", "UiIgnoreFocusBrush", "UiCancelHoverBrush",
            "UiCancelPressedBrush", "UiCircleHoverBrush", "UiCircleCheckedBrush",
            "UiCircleCheckedHoverBrush", "UiCardCheckedBrush", "UiStackBadgeBrush",
            "UiStackBadgeCheckedBrush", "UiIgnoredBadgeBrush", "UiScrimBrush", "UiLogoBackBrush"
        };

        private static readonly string[] ThemeBorderKeys = new string[]
        {
            "UiBorderBrush", "UiSecondaryBorderBrush", "UiSecondaryHoverBorderBrush",
            "UiSelectorBorderBrush", "UiSelectorHoverBorderBrush",
            "UiNavActiveBorderBrush", "UiNavActiveHoverBorderBrush", "UiAccentBorderBrush"
        };

        private static readonly string[] ThemePreservedKeys = new string[]
        {
            "UiWindowFrameOuterBrush", "UiWindowFrameInnerBrush", "UiHitTestUnderlayBrush",
            "UiIconButtonFillBrush", "UiIconButtonBorderBrush",
            "UiIconHoverBrush", "UiIconPressedBrush", "UiIconHoverBorderBrush",
            "UiPinActiveBrush", "UiPinActiveBorderBrush",
            "UiLinkFillBrush", "UiLinkBorderBrush", "UiLinkHoverBrush", "UiLinkPressedBrush",
            "UiActiveFillBrush", "UiChromeDisabledOpacity",
            "UiSubtleBorderBrush", "UiCardCheckedBorderBrush", "UiIgnoredBorderBrush",
            "UiSelectionFillBrush", "UiSelectionBorderBrush"
        };

        private static readonly string[] ThemePreservedTransparentKeys = new string[]
        {
            "UiWindowFrameOuterTransparentBrush", "UiWindowFrameInnerTransparentBrush",
            "UiHitTestUnderlayTransparentBrush",
            "UiIconButtonFillTransparentBrush", "UiIconButtonBorderTransparentBrush",
            "UiIconHoverTransparentBrush", "UiIconPressedTransparentBrush",
            "UiIconHoverBorderTransparentBrush", "UiPinActiveTransparentBrush",
            "UiPinActiveBorderTransparentBrush", "UiLinkFillTransparentBrush",
            "UiLinkBorderTransparentBrush", "UiLinkHoverTransparentBrush",
            "UiLinkPressedTransparentBrush", "UiActiveFillTransparentBrush",
            "UiChromeDisabledOpacityTransparent", "UiSubtleBorderTransparentBrush",
            "UiCardCheckedBorderTransparentBrush", "UiIgnoredBorderTransparentBrush",
            "UiSelectionFillTransparentBrush", "UiSelectionBorderTransparentBrush"
        };

        private static readonly string[] ThemeForegroundKeys = new string[]
        {
            "UiPrimaryForegroundBrush", "UiCheckMarkBrush", "UiLogoBarBrush", "UiLogoCircleBrush",
            "UiTextInkBrush", "UiTextInkSoftBrush", "UiTextMutedBrush", "UiTextFaintBrush",
            "UiTextAccentBrush", "UiTextIgnoredBrush", "UiTextErrorBrush", "UiTextWarningBrush",
            "UiTextSecondaryBrush", "UiTextIconButtonBrush", "UiTextRowBrush", "UiTextLinkBrush",
            "UiTextIgnoreBrush", "UiTextIgnoreHoverBrush", "UiTextCheckedBrush",
            "UiTextCheckedSoftBrush", "UiTextStackBrush", "UiTextIgnoredRowBrush",
            "UiTextIgnoredTotalBrush", "UiTextIgnoredStackBrush"
        };

        private string _saveErrorDetail;
        private string _shortcutError;
        private IntPtr _hotkeyWindowHandle = IntPtr.Zero;
        private HwndSource _hotkeySource;
        private bool _hotkeyRegistered;
        private bool _hotkeyCapturing;
        private string _hotkeyRegistrationError;
        private MinecraftTextureProvider _textureProvider;
        private string _textureProviderFolder;
        private bool _showTextures;
        private Action<string> _textureErrorNotifier;
        private bool _isTransparent;

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _hotkeyWindowHandle = new WindowInteropHelper(this).Handle;
            _hotkeySource = HwndSource.FromHwnd(_hotkeyWindowHandle);
            if (_hotkeySource != null)
            {
                _hotkeySource.AddHook(HotkeyWndProc);
            }

            string error;
            if (TryRegisterHotkey(CurrentHotkeyModifiers, CurrentHotkeyVirtualKey, out error))
            {
                _hotkeyRegistrationError = null;
                SetHotkeyStatus("按 Esc 可以返回主界面。", Palette.Muted);
            }
            else
            {
                _hotkeyRegistrationError = error;
                SetHotkeyStatus(error, Palette.WarningText);
            }

            UpdateHotkeyUi();
        }

        protected override void OnClosed(EventArgs e)
        {
            UnregisterCurrentHotkey();
            if (_hotkeySource != null)
            {
                _hotkeySource.RemoveHook(HotkeyWndProc);
                _hotkeySource = null;
            }

            base.OnClosed(e);
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            CaptureWindowPlacement();
            SaveStateSafe();
            base.OnClosing(e);
        }

        private void RestoreWindowPlacement()
        {
            double left;
            double top;
            double width;
            double height;
            if (!WindowPlacementPolicy.TryRestore(
                _state.WindowLeft,
                _state.WindowTop,
                _state.WindowWidth,
                _state.WindowHeight,
                DefaultWindowWidth,
                DefaultWindowHeight,
                MinimumWindowWidth,
                MinimumWindowHeight,
                SystemParameters.VirtualScreenLeft,
                SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth,
                SystemParameters.VirtualScreenHeight,
                out left,
                out top,
                out width,
                out height))
            {
                return;
            }

            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = left;
            Top = top;
            Width = width;
            Height = height;
        }

        private void CaptureWindowPlacement()
        {
            Rect bounds = WindowState == WindowState.Normal
                ? new Rect(Left, Top, ActualWidth, ActualHeight)
                : RestoreBounds;
            if (bounds.IsEmpty ||
                double.IsNaN(bounds.Left) || double.IsInfinity(bounds.Left) ||
                double.IsNaN(bounds.Top) || double.IsInfinity(bounds.Top) ||
                double.IsNaN(bounds.Width) || double.IsInfinity(bounds.Width) ||
                double.IsNaN(bounds.Height) || double.IsInfinity(bounds.Height) ||
                bounds.Width <= 0 || bounds.Height <= 0)
            {
                return;
            }

            _state.WindowLeft = bounds.Left;
            _state.WindowTop = bounds.Top;
            _state.WindowWidth = bounds.Width;
            _state.WindowHeight = bounds.Height;
        }

        private IntPtr HotkeyWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == GlobalHotkey.WmHotkey && wParam.ToInt32() == PinHotkeyId)
            {
                TogglePinFromHotkey();
                handled = true;
            }

            return IntPtr.Zero;
        }

        private void LoadInitialState()
        {
            string folder = _state.LastFolder;
            if (string.IsNullOrWhiteSpace(folder))
            {
                _folder = null;
                ShowNoFolderState();
                UpdateChrome();
                return;
            }

            if (!Directory.Exists(folder))
            {
                _folder = folder;
                _files.Clear();
                _currentFile = null;
                _parsed = null;
                _rows.Clear();
                ShowEmpty(EmptyKind.ScanError, "找不到这个文件夹",
                    "它可能已被移动或删除，请重新选择材料列表所在文件夹。");
                UpdateChrome();
                return;
            }

            OpenFolder(folder, _state.LastFile);
        }

        private void OpenFolder(string folder, string preferredFile)
        {
            CloseFilePopup();
            _folder = folder;
            _state.LastFolder = folder;
            EnsureTextureProvider(folder);

            try
            {
                _files = MaterialFileScanner.FindMaterialFiles(folder);
            }
            catch (Exception ex)
            {
                _files = new System.Collections.Generic.List<MaterialFileEntry>();
                _currentFile = null;
                _parsed = null;
                _rows.Clear();
                _state.LastFile = null;
                ShowEmpty(EmptyKind.ScanError, "无法读取这个文件夹", FriendlyScanError(ex));
                UpdateChrome();
                SaveStateSafe();
                return;
            }

            MaterialFileEntry selected = FindFileByPath(_files, preferredFile);
            if (selected == null && _files.Count > 0)
            {
                selected = _files[0];
            }

            if (selected == null)
            {
                _currentFile = null;
                _parsed = null;
                _rows.Clear();
                _state.LastFile = null;
                ShowEmpty(EmptyKind.NoTxt, "这个文件夹里没有材料清单",
                    "换一个文件夹，或把 Litematica 导出的 TXT / CSV 材料列表放进来后点右上角更新。");
                UpdateChrome();
                SaveStateSafe();
                return;
            }

            SelectFile(selected, true);
        }

        private void SelectFile(MaterialFileEntry file, bool persist)
        {
            if (file == null)
            {
                return;
            }

            bool sameFile = _currentFile != null && PathEquals(_currentFile.FullPath, file.FullPath);
            _currentFile = file;
            _state.LastFile = file.FullPath;

            try
            {
                ParsedMaterialList parsed = MaterialListParser.ParseFile(file.FullPath);
                FileProgress saved = null;
                _state.Files.TryGetValue(StateStore.PathKey(file.FullPath), out saved);
                ObservableCollection<MaterialRow> restoredIgnored;
                ObservableCollection<MaterialRow> restored =
                    MaterialQueue.BuildQueues(parsed, saved, out restoredIgnored);
                _parsed = parsed;
                ReplaceRows(restored);
                ReplaceIgnoredRows(restoredIgnored);
                if (!sameFile)
                {
                    _showIgnored = false;
                }

                _scrollMainToTop = false;
                ScrollRowsToTop();
            }
            catch (Exception ex)
            {
                _parsed = null;
                _rows.Clear();
                _ignoredRows.Clear();
                _showIgnored = false;
                ShowEmpty(EmptyKind.ParseError, "这份清单暂时读不出来", FriendlyParseError(ex));
            }

            UpdateChrome();
            if (persist)
            {
                SaveStateSafe();
            }
        }

        private void ReplaceRows(ObservableCollection<MaterialRow> rows)
        {
            ClearSelectedRow();
            _rows.Clear();
            foreach (MaterialRow row in rows)
            {
                _rows.Add(row);
            }
        }

        private void ReplaceIgnoredRows(ObservableCollection<MaterialRow> rows)
        {
            ClearSelectedRow();
            _ignoredRows.Clear();
            foreach (MaterialRow row in rows)
            {
                _ignoredRows.Add(row);
            }
        }

        private static MaterialFileEntry FindFileByPath(System.Collections.Generic.List<MaterialFileEntry> files, string path)
        {
            if (files == null || string.IsNullOrWhiteSpace(path))
            {
                return null;
            }

            foreach (MaterialFileEntry entry in files)
            {
                if (PathEquals(entry.FullPath, path))
                {
                    return entry;
                }
            }

            return null;
        }

        private static bool PathEquals(string left, string right)
        {
            if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right))
            {
                return false;
            }

            try
            {
                return string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static string FriendlyScanError(Exception ex)
        {
            if (ex is DirectoryNotFoundException)
            {
                return "找不到这个文件夹，它可能已被移动或删除。请重新选择。";
            }

            if (ex is UnauthorizedAccessException)
            {
                return "没有权限读取这个文件夹，请换一个位置。";
            }

            if (ex is IOException)
            {
                return "读取文件夹时出错：" + ex.Message;
            }

            return "读取文件夹时出错：" + ex.Message;
        }

        private static string FriendlyParseError(Exception ex)
        {
            if (ex is MaterialListParseException)
            {
                return ex.Message;
            }

            if (ex is FileNotFoundException || ex is DirectoryNotFoundException)
            {
                return "文件可能已被移动或删除，请刷新文件夹后再试。";
            }

            if (ex is UnauthorizedAccessException)
            {
                return "没有权限读取这个文件，请检查文件是否被其他程序独占。";
            }

            if (ex is IOException)
            {
                return "读取文件时出错：" + ex.Message;
            }

            return "读取这份材料清单时出错：" + ex.Message;
        }

        private void ShowNoFolderState()
        {
            ShowEmpty(EmptyKind.NoFolder, "选一个材料文件夹",
                "选中 Litematica 材料列表所在的文件夹，这里会自动找出里面的全部 TXT / CSV 文件。");
        }

        private void ShowEmpty(EmptyKind kind, string title, string description)
        {
            _showIgnored = false;
            _scrollMainToTop = false;
            ClearSelectedRow();
            _ignoredRows.Clear();
            _ignoredScroll.Visibility = Visibility.Collapsed;
            _progressPanel.Visibility = Visibility.Visible;
            _ignoreSummaryPanel.Visibility = Visibility.Collapsed;
            _rowsScroll.Visibility = Visibility.Collapsed;
            _emptyState.Visibility = Visibility.Visible;
            _columnHeader.Visibility = Visibility.Collapsed;
            ConfigureEmpty(kind, title, description);
        }

        private void ConfigureEmpty(EmptyKind kind, string title, string description)
        {
            _emptyKind = kind;
            _emptyTitle.Text = title;
            _emptyDesc.Text = description;

            switch (kind)
            {
                case EmptyKind.NoFolder:
                    _emptyIconBadge.SetResourceReference(Border.BackgroundProperty, "UiAccentSoftBrush");
                    _emptyGlyph.Text = GlyphEmptyFolder;
                    SetThemedForeground(_emptyGlyph, TextBlock.ForegroundProperty, Palette.Accent);
                    _emptyButton.Content = "选择文件夹";
                    break;
                case EmptyKind.NoTxt:
                    _emptyIconBadge.SetResourceReference(Border.BackgroundProperty, "UiAccentSoftBrush");
                    _emptyGlyph.Text = GlyphDocument;
                    SetThemedForeground(_emptyGlyph, TextBlock.ForegroundProperty, Palette.Accent);
                    _emptyButton.Content = "更换文件夹";
                    break;
                case EmptyKind.ScanError:
                    _emptyIconBadge.SetResourceReference(Border.BackgroundProperty, "UiErrorSoftBrush");
                    _emptyGlyph.Text = GlyphError;
                    SetThemedForeground(_emptyGlyph, TextBlock.ForegroundProperty, Palette.Error);
                    _emptyButton.Content = "重新选择文件夹";
                    break;
                case EmptyKind.ParseError:
                    _emptyIconBadge.SetResourceReference(Border.BackgroundProperty, "UiErrorSoftBrush");
                    _emptyGlyph.Text = GlyphError;
                    SetThemedForeground(_emptyGlyph, TextBlock.ForegroundProperty, Palette.Error);
                    _emptyButton.Content = "重新读取";
                    break;
                case EmptyKind.MainEmpty:
                    _emptyIconBadge.SetResourceReference(Border.BackgroundProperty, "UiIgnoredSoftBrush");
                    _emptyGlyph.Text = GlyphEmptyFolder;
                    SetThemedForeground(_emptyGlyph, TextBlock.ForegroundProperty, Palette.IgnoredText);
                    _emptyButton.Content = "查看忽略列表";
                    break;
                case EmptyKind.IgnoreEmpty:
                    _emptyIconBadge.SetResourceReference(Border.BackgroundProperty, "UiIgnoredSoftBrush");
                    _emptyGlyph.Text = GlyphDocument;
                    SetThemedForeground(_emptyGlyph, TextBlock.ForegroundProperty, Palette.IgnoredText);
                    _emptyButton.Content = "返回材料清单";
                    break;
            }
        }

        private void UpdateChrome()
        {
            // Compact folder chooser.
            if (string.IsNullOrWhiteSpace(_folder))
            {
                _folderNameText.Text = "选择文件夹";
                SetThemedForeground(_folderNameText, TextBlock.ForegroundProperty, Palette.Accent);
                SetThemedForeground(_folderGlyphText, TextBlock.ForegroundProperty, Palette.Accent);
                SetThemedForeground(_folderChevronText, TextBlock.ForegroundProperty, Palette.Accent);
                _folderButton.ToolTip = "选择 Litematica 材料列表所在的文件夹";
                AutomationProperties.SetName(_folderButton, "选择材料列表所在文件夹");
            }
            else
            {
                _folderNameText.Text = GetFolderDisplayName(_folder);
                SetThemedForeground(_folderNameText, TextBlock.ForegroundProperty, Palette.Ink);
                SetThemedForeground(_folderGlyphText, TextBlock.ForegroundProperty, Palette.Accent);
                SetThemedForeground(_folderChevronText, TextBlock.ForegroundProperty, Palette.Muted);
                _folderButton.ToolTip = "更换文件夹 · 当前：" + _folder;
                AutomationProperties.SetName(_folderButton, "更换材料文件夹");
            }

            _refreshButton.IsEnabled = !string.IsNullOrWhiteSpace(_folder);
            _refreshButton.ToolTip = _refreshButton.IsEnabled
                ? "更新并排序：重新读取当前材料清单，按需求总数从高到低排列材料清单和忽略列表，已勾选项留在末尾"
                : "选择文件夹后可以更新排序";

            // File selector button.
            bool hasCurrentFile = _currentFile != null;
            _fileButton.IsEnabled = _files.Count > 0;
            if (hasCurrentFile)
            {
                _fileNameText.Text = _parsed != null && !string.IsNullOrWhiteSpace(_parsed.Title)
                    ? _parsed.Title
                    : _currentFile.Name;
                SetThemedForeground(_fileNameText, TextBlock.ForegroundProperty, Palette.Ink);
                SetThemedForeground(_fileGlyphText, TextBlock.ForegroundProperty, Palette.Accent);
                _fileGlyphText.Visibility = Visibility.Visible;
                _chevronText.Visibility = Visibility.Visible;
                _fileButton.ToolTip = _currentFile.Name;
            }
            else
            {
                _fileNameText.Text = _files.Count == 0
                    ? (string.IsNullOrWhiteSpace(_folder) ? "请先选择文件夹" : "这个文件夹里没有材料清单")
                    : "请选择材料清单";
                SetThemedForeground(_fileNameText, TextBlock.ForegroundProperty, Palette.Faint);
                SetThemedForeground(_fileGlyphText, TextBlock.ForegroundProperty, Palette.Faint);
                _fileGlyphText.Visibility = Visibility.Collapsed;
                _chevronText.Visibility = Visibility.Collapsed;
                _fileButton.ToolTip = "暂无可选的材料清单";
            }

            ApplyRowIcons();
            UpdateProgress();
            UpdateNavigation();
            UpdateListView();
            UpdateHint();
        }

        private void UpdateNavigation()
        {
            int activeCount = _rows.Count;
            int ignoredCount = _ignoredRows.Count;
            bool loaded = _parsed != null;
            bool mainActive = !loaded || !_showIgnored;
            bool ignoreActive = loaded && _showIgnored;

            _mainTabBadgeText.Text = activeCount.ToString(CultureInfo.InvariantCulture);
            _ignoreTabBadgeText.Text = ignoredCount.ToString(CultureInfo.InvariantCulture);
            _ignoreTabButton.IsEnabled = loaded;
            _mainTabButton.Tag = mainActive ? "active" : null;
            _ignoreTabButton.Tag = ignoreActive ? "active" : null;

            _mainTabTitle.SetResourceReference(TextBlock.ForegroundProperty,
                mainActive ? "UiTextInkBrush" : "UiTextMutedBrush");
            _ignoreTabTitle.SetResourceReference(TextBlock.ForegroundProperty,
                ignoreActive ? "UiTextInkBrush" : "UiTextMutedBrush");

            _mainTabBadge.SetResourceReference(Border.BackgroundProperty,
                mainActive ? "UiAccentSoftBrush" : "UiNavBadgeBrush");
            _mainTabBadgeText.SetResourceReference(TextBlock.ForegroundProperty,
                mainActive ? "UiTextAccentBrush" : "UiTextMutedBrush");
            _ignoreTabBadge.SetResourceReference(Border.BackgroundProperty,
                ignoreActive ? "UiAccentSoftBrush" : "UiNavBadgeBrush");
            _ignoreTabBadgeText.SetResourceReference(TextBlock.ForegroundProperty,
                ignoreActive ? "UiTextAccentBrush" : "UiTextIgnoredBrush");

            AutomationProperties.SetName(_mainTabButton,
                "材料清单菜单，" + activeCount.ToString(CultureInfo.InvariantCulture) + " 项");
            AutomationProperties.SetName(_ignoreTabButton,
                "忽略列表菜单，" + ignoredCount.ToString(CultureInfo.InvariantCulture) + " 项");
            UpdateIgnoreSummary(ignoredCount);
        }

        private void UpdateIgnoreSummary(int ignoredCount)
        {
            _ignoreSummary.Inlines.Clear();
            Run prefix = new Run("忽略中 ")
            {
                FontSize = 11.5,
                FontFamily = UiFont
            };
            SetThemedForeground(prefix, TextElement.ForegroundProperty, Palette.Muted);
            _ignoreSummary.Inlines.Add(prefix);
            Run count = new Run(ignoredCount.ToString(CultureInfo.InvariantCulture))
            {
                FontSize = 14,
                FontFamily = NumberFont,
                FontWeight = FontWeights.SemiBold
            };
            SetThemedForeground(count, TextElement.ForegroundProperty, Palette.Accent);
            _ignoreSummary.Inlines.Add(count);
            Run suffix = new Run(" 项 · 不参与主列表进度")
            {
                FontSize = 11.5,
                FontFamily = UiFont
            };
            SetThemedForeground(suffix, TextElement.ForegroundProperty, Palette.Muted);
            _ignoreSummary.Inlines.Add(suffix);
        }

        private void UpdateListView()
        {
            EnsureSelectionValid();
            if (_parsed == null)
            {
                return;
            }

            _progressPanel.Visibility = _showIgnored ? Visibility.Collapsed : Visibility.Visible;
            _ignoreSummaryPanel.Visibility = _showIgnored ? Visibility.Visible : Visibility.Collapsed;

            if (!_showIgnored)
            {
                _ignoredScroll.Visibility = Visibility.Collapsed;
                if (_rows.Count > 0)
                {
                    ConfigureColumnHeader(false, _showTextures);
                    _rowsScroll.Visibility = Visibility.Visible;
                    _emptyState.Visibility = Visibility.Collapsed;
                    _columnHeader.Visibility = Visibility.Visible;
                    _emptyKind = EmptyKind.None;
                }
                else
                {
                    _rowsScroll.Visibility = Visibility.Collapsed;
                    _emptyState.Visibility = Visibility.Visible;
                    _columnHeader.Visibility = Visibility.Collapsed;
                    ConfigureEmpty(EmptyKind.MainEmpty, "主列表里暂时没有材料",
                        "全部材料都在忽略列表里。切换到忽略列表，打勾或取消忽略，把它们放回主队列并重新排序。");
                }
            }
            else
            {
                _rowsScroll.Visibility = Visibility.Collapsed;
                if (_ignoredRows.Count > 0)
                {
                    ConfigureColumnHeader(true, _showTextures);
                    _ignoredScroll.Visibility = Visibility.Visible;
                    _emptyState.Visibility = Visibility.Collapsed;
                    _columnHeader.Visibility = Visibility.Visible;
                    _emptyKind = EmptyKind.None;
                }
                else
                {
                    _ignoredScroll.Visibility = Visibility.Collapsed;
                    _emptyState.Visibility = Visibility.Visible;
                    _columnHeader.Visibility = Visibility.Collapsed;
                    ConfigureEmpty(EmptyKind.IgnoreEmpty, "忽略列表是空的",
                        "在主材料列表里点「忽略」，暂时不需要的材料就会放到这里，不再占用主队列。");
                }
            }
        }

        private void UpdateProgress()
        {
            int total = _rows.Count;
            int checkedCount = 0;
            foreach (MaterialRow row in _rows)
            {
                if (row.IsChecked)
                {
                    checkedCount++;
                }
            }

            _progressSummary.Inlines.Clear();
            if (total == 0)
            {
                bool allIgnored = _parsed != null && _ignoredRows.Count > 0;
                Run emptyRun = new Run(allIgnored ? "主队列为空" : "暂无材料")
                {
                    FontSize = 11.5,
                    FontFamily = UiFont
                };
                SetThemedForeground(emptyRun, TextElement.ForegroundProperty, Palette.Muted);
                _progressSummary.Inlines.Add(emptyRun);
                _percentText.Text = "—";
                SetThemedForeground(_percentText, TextBlock.ForegroundProperty, Palette.Faint);
                _progressBar.Maximum = 1;
                _progressBar.Value = 0;
            }
            else
            {
                Run lead = new Run("已完成 ")
                {
                    FontSize = 11.5,
                    FontFamily = UiFont
                };
                SetThemedForeground(lead, TextElement.ForegroundProperty, Palette.Muted);
                _progressSummary.Inlines.Add(lead);
                Run count = new Run(checkedCount.ToString(CultureInfo.InvariantCulture))
                {
                    FontSize = 14,
                    FontFamily = NumberFont,
                    FontWeight = FontWeights.SemiBold
                };
                SetThemedForeground(count, TextElement.ForegroundProperty, Palette.Accent);
                _progressSummary.Inlines.Add(count);
                Run tail = new Run(" / " + total.ToString(CultureInfo.InvariantCulture) + " 项")
                {
                    FontSize = 11.5,
                    FontFamily = UiFont
                };
                SetThemedForeground(tail, TextElement.ForegroundProperty, Palette.Muted);
                _progressSummary.Inlines.Add(tail);
                int percent = (int)Math.Round(checkedCount * 100.0 / total, MidpointRounding.AwayFromZero);
                _percentText.Text = percent.ToString(CultureInfo.InvariantCulture) + "%";
                SetThemedForeground(_percentText, TextBlock.ForegroundProperty, Palette.Accent);
                _progressBar.Maximum = total;
                _progressBar.Value = checkedCount;
            }

            _resetButton.IsEnabled = _parsed != null &&
                                     !MaterialQueue.MatchesSourceState(_rows, _ignoredRows, _parsed);
            AutomationProperties.SetName(_progressBar,
                total == 0 ? (_parsed != null && _ignoredRows.Count > 0 ? "完成进度：主队列为空" : "完成进度：暂无材料") :
                "完成进度：" + checkedCount.ToString(CultureInfo.InvariantCulture) + " / " + total.ToString(CultureInfo.InvariantCulture));
        }

        private void UpdateHint()
        {
            if (_saveFailed)
            {
                _hintText.Text = "进度未能保存到本机，请检查文件夹权限。";
                SetThemedForeground(_hintText, TextBlock.ForegroundProperty, Palette.WarningText);
                _hintText.ToolTip = _saveErrorDetail;
                _hintText.Visibility = Visibility.Visible;
            }
            else if (!string.IsNullOrEmpty(_shortcutError))
            {
                _hintText.Text = "桌面快捷方式没创建成功，可以手动右键程序创建。";
                SetThemedForeground(_hintText, TextBlock.ForegroundProperty, Palette.WarningText);
                _hintText.ToolTip = _shortcutError;
                _hintText.Visibility = Visibility.Visible;
            }
            else
            {
                _hintText.Text = string.Empty;
                _hintText.ToolTip = null;
                _hintText.Visibility = Visibility.Collapsed;
            }
        }

        private static string GetFolderDisplayName(string folder)
        {
            string trimmed = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string name = Path.GetFileName(trimmed);
            return string.IsNullOrWhiteSpace(name) ? folder : name;
        }

        private void SaveStateSafe()
        {
            try
            {
                _store.Save(_state);
                _saveFailed = false;
                _saveErrorDetail = null;
            }
            catch (Exception ex)
            {
                _saveFailed = true;
                _saveErrorDetail = ex.Message;
            }

            UpdateHint();
        }

        /// <summary>Called once from Program on startup; existing shortcuts are never overwritten.</summary>
        public void EnsureFirstRunShortcut()
        {
            if (_state.ShortcutCreated)
            {
                return;
            }

            string error;
            string exePath = Assembly.GetExecutingAssembly().Location;
            string shortcutPath = DesktopShortcut.GetDefaultShortcutPath();
            if (DesktopShortcut.EnsureExists(
                shortcutPath,
                exePath,
                DesktopShortcut.DefaultDescription,
                out error))
            {
                _shortcutError = null;
                _state.ShortcutCreated = true;
                SaveStateSafe();
                return;
            }

            _shortcutError = error;
            UpdateHint();
        }

        private void PersistProgress()
        {
            if (_currentFile == null || _parsed == null)
            {
                return;
            }

            FileProgress progress = new FileProgress();
            foreach (MaterialRow row in _rows)
            {
                progress.Queue.Add(row.Name);
                if (row.IsChecked)
                {
                    progress.Checked.Add(row.Name);
                }
            }

            foreach (MaterialRow row in _ignoredRows)
            {
                progress.Ignored.Add(row.Name);
            }

            _state.Files[StateStore.PathKey(_currentFile.FullPath)] = progress;
            SaveStateSafe();
        }

        private void EnsureTextureProvider(string folder)
        {
            if (_textureProvider != null && PathEquals(_textureProviderFolder, folder))
            {
                return;
            }

            _textureProviderFolder = folder;
            try
            {
                _textureProvider = MinecraftTextureProvider.CreateForFolder(
                    folder, StateStore.ResolveDataDirectory());
            }
            catch
            {
                try
                {
                    _textureProvider = MinecraftTextureProvider.CreateForPaths(
                        null, null, Path.Combine(StateStore.ResolveDataDirectory(), "textures"));
                }
                catch
                {
                    _textureProvider = null;
                }
            }
        }

        private void ApplyRowIcons()
        {
            string ignoredError;
            ApplyRowIcons(out ignoredError);
        }

        private int ApplyRowIcons(out string firstError)
        {
            firstError = null;
            if (!_showTextures || _textureProvider == null)
            {
                return 0;
            }

            string firstActiveError;
            string firstIgnoredError;
            int failed = ApplyRowIconsTo(_rows, out firstActiveError);
            failed += ApplyRowIconsTo(_ignoredRows, out firstIgnoredError);
            firstError = firstActiveError ?? firstIgnoredError;
            return failed;
        }

        private int ApplyRowIconsTo(ObservableCollection<MaterialRow> rows, out string firstError)
        {
            firstError = null;
            int failed = 0;
            foreach (MaterialRow row in rows)
            {
                string uri;
                string error;
                if (_textureProvider.TryGetIconUri(row.Name, out uri, out error))
                {
                    row.IconPath = uri;
                }
                else
                {
                    row.IconPath = uri;
                    failed++;
                    if (firstError == null)
                    {
                        firstError = error;
                    }
                }
            }

            return failed;
        }

        private void OnTextureToggleClick(object sender, RoutedEventArgs e)
        {
            _showTextures = !_showTextures;
            int failed = 0;
            string firstError = null;
            if (_showTextures)
            {
                if (_textureProvider == null)
                {
                    failed = _rows.Count + _ignoredRows.Count;
                    firstError = "没有找到本机 Minecraft 的客户端资源。";
                }
                else
                {
                    failed = ApplyRowIcons(out firstError);
                }
            }

            UpdateTextureUi();
            if (_showTextures && failed > 0 && _textureErrorNotifier != null)
            {
                string message =
                    "读取本机 Minecraft 贴图时遇到错误，可能是游戏版本过低或资源格式不兼容导致的。";
                if (!string.IsNullOrWhiteSpace(firstError))
                {
                    message += "\n\n具体信息：" + firstError;
                }

                message += "\n\n有 " + failed.ToString(CultureInfo.InvariantCulture) +
                           " 个物品没有读到贴图，会先用占位图显示。";
                _textureErrorNotifier(message);
            }
        }

        private void UpdateTextureUi()
        {
            if (_textureButton == null || _textureLabelText == null)
            {
                return;
            }

            _textureButton.SetResourceReference(Control.BackgroundProperty,
                _showTextures ? "UiActiveFillBrush" : "UiLinkFillBrush");
            _textureButton.Tag = _showTextures ? "active" : null;
            _textureLabelText.SetResourceReference(TextBlock.ForegroundProperty,
                _showTextures ? "UiTextAccentBrush" : "UiTextInkSoftBrush");
            _textureButton.ToolTip = _showTextures
                ? "隐藏物品贴图"
                : "显示物品贴图（从本机 Minecraft 读取）";
            AutomationProperties.SetName(_textureButton, _showTextures ? "隐藏物品贴图" : "显示物品贴图");
            _rowsList.ItemTemplate = (DataTemplate)FindResource(
                _showTextures ? "MaterialRowTemplate" : "MaterialRowTemplateNoIcons");
            _ignoredList.ItemTemplate = (DataTemplate)FindResource(
                _showTextures ? "IgnoredRowTemplate" : "IgnoredRowTemplateNoIcons");

            if (_parsed != null &&
                ((_showIgnored && _ignoredRows.Count > 0) || (!_showIgnored && _rows.Count > 0)))
            {
                ConfigureColumnHeader(_showIgnored, _showTextures);
            }
        }

        private void OnTransparentToggleClick(object sender, RoutedEventArgs e)
        {
            _isTransparent = !_isTransparent;
            CloseFilePopup();
            UpdateTransparentUi();
        }

        private void UpdateTransparentUi()
        {
            ApplyTransparentTheme();
            if (_transparentButton == null || _transparentLabelText == null)
            {
                return;
            }

            _transparentButton.SetResourceReference(Control.BackgroundProperty,
                _isTransparent ? "UiActiveFillBrush" : "UiLinkFillBrush");
            _transparentButton.Tag = _isTransparent ? "active" : null;
            _transparentLabelText.SetResourceReference(TextBlock.ForegroundProperty,
                _isTransparent ? "UiTextAccentBrush" : "UiTextInkSoftBrush");
            _transparentButton.ToolTip = _isTransparent
                ? "恢复不透明"
                : "透明化（方便对照游戏画面）";
            AutomationProperties.SetName(_transparentButton, _isTransparent ? "恢复窗口不透明" : "透明化窗口");
        }

        private void CaptureThemeResources()
        {
            foreach (string key in ThemeBackgroundKeys)
            {
                CaptureThemeResource(key);
            }

            foreach (string key in ThemeBorderKeys)
            {
                CaptureThemeResource(key);
            }

            foreach (string key in ThemeForegroundKeys)
            {
                CaptureThemeResource(key);
            }

            foreach (string key in ThemePreservedKeys)
            {
                CaptureThemeResource(key);
            }

            foreach (string key in ThemePreservedTransparentKeys)
            {
                if (!Resources.Contains(key) || Resources[key] == null)
                {
                    throw new InvalidOperationException("界面缺少透明化资源：" + key);
                }
            }
        }

        private void CaptureThemeResource(string key)
        {
            if (!Resources.Contains(key) || Resources[key] == null)
            {
                throw new InvalidOperationException("界面缺少主题资源：" + key);
            }

            _normalThemeResources[key] = Resources[key];
        }

        private void ApplyTransparentTheme()
        {
            foreach (string key in ThemeBackgroundKeys)
            {
                Resources[key] = _isTransparent ? Brushes.Transparent : _normalThemeResources[key];
            }

            foreach (string key in ThemeBorderKeys)
            {
                Resources[key] = _isTransparent ? Brushes.Transparent : _normalThemeResources[key];
            }

            for (int i = 0; i < ThemePreservedKeys.Length; i++)
            {
                Resources[ThemePreservedKeys[i]] = _isTransparent
                    ? Resources[ThemePreservedTransparentKeys[i]]
                    : _normalThemeResources[ThemePreservedKeys[i]];
            }

            foreach (string key in ThemeForegroundKeys)
            {
                Resources[key] = _isTransparent ? Brushes.White : _normalThemeResources[key];
            }

            // The little check disc in the brand mark stays green; its tick and bars are white.
            Resources["UiLogoCircleBrush"] = _isTransparent
                ? Palette.Accent
                : _normalThemeResources["UiLogoCircleBrush"];
        }

        private void ScrollRowsToTop()
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
            {
                _rowsScroll.ScrollToTop();
            }));
        }

        private void ScrollActiveListToTop()
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
            {
                if (_showIgnored)
                {
                    _ignoredScroll.ScrollToTop();
                }
                else
                {
                    _rowsScroll.ScrollToTop();
                }
            }));
        }

        // ---- Keyboard row selection ---------------------------------------------------

        private ObservableCollection<MaterialRow> ActiveRows
        {
            get { return _showIgnored ? _ignoredRows : _rows; }
        }

        private void ClearSelectedRow()
        {
            if (_selectedRow != null)
            {
                _selectedRow.IsSelected = false;
                _selectedRow = null;
            }
        }

        private void SetSelectedRow(MaterialRow row, bool scrollIntoView)
        {
            if (!ReferenceEquals(_selectedRow, row))
            {
                if (_selectedRow != null)
                {
                    _selectedRow.IsSelected = false;
                }

                _selectedRow = row;
                if (_selectedRow != null)
                {
                    _selectedRow.IsSelected = true;
                }
            }

            if (row != null && scrollIntoView)
            {
                ScrollSelectedRowIntoView();
            }
        }

        private void EnsureSelectionValid()
        {
            if (_selectedRow != null && !ActiveRows.Contains(_selectedRow))
            {
                ClearSelectedRow();
            }
        }

        private void SelectRowAt(ObservableCollection<MaterialRow> rows, int index)
        {
            if (rows == null || rows.Count == 0)
            {
                ClearSelectedRow();
                return;
            }

            if (index < 0)
            {
                index = 0;
            }
            else if (index >= rows.Count)
            {
                index = rows.Count - 1;
            }

            SetSelectedRow(rows[index], true);
        }

        private void MoveSelection(int delta)
        {
            ObservableCollection<MaterialRow> rows = ActiveRows;
            if (rows.Count == 0)
            {
                ClearSelectedRow();
                return;
            }

            int index = _selectedRow == null ? -1 : rows.IndexOf(_selectedRow);
            if (delta < 0)
            {
                index = index < 0 ? rows.Count - 1 : Math.Max(0, index - 1);
            }
            else
            {
                index = index < 0 ? 0 : Math.Min(rows.Count - 1, index + 1);
            }

            SetSelectedRow(rows[index], true);
        }

        private void ScrollSelectedRowIntoView()
        {
            MaterialRow row = _selectedRow;
            if (row == null)
            {
                return;
            }

            ItemsControl list = _showIgnored ? _ignoredList : _rowsList;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
            {
                if (!ReferenceEquals(_selectedRow, row))
                {
                    return;
                }

                FrameworkElement container = list.ItemContainerGenerator.ContainerFromItem(row) as FrameworkElement;
                if (container != null)
                {
                    container.BringIntoView();
                }
            }));
        }

        private bool MatchesListShortcut(int shortcutIndex, uint modifiers, int virtualKey)
        {
            return ListShortcutModifiers(shortcutIndex) == modifiers &&
                   ListShortcutKey(shortcutIndex) == virtualKey;
        }

        private bool HandleListShortcutInput(Key key, ModifierKeys modifiers, bool isRepeat)
        {
            if (_parsed == null || _hotkeyCapturing || _listShortcutCaptureIndex >= 0 ||
                (modifiers & ModifierKeys.Windows) != 0)
            {
                return false;
            }

            int virtualKey = KeyInterop.VirtualKeyFromKey(key);
            if (virtualKey <= 0)
            {
                return false;
            }

            uint winModifiers = (uint)(modifiers & (ModifierKeys.Alt | ModifierKeys.Control | ModifierKeys.Shift));
            if (MatchesListShortcut(ListShortcutSelectPrevious, winModifiers, virtualKey))
            {
                MoveSelection(-1);
                return true;
            }

            if (MatchesListShortcut(ListShortcutSelectNext, winModifiers, virtualKey))
            {
                MoveSelection(1);
                return true;
            }

            if (MatchesListShortcut(ListShortcutCheck, winModifiers, virtualKey))
            {
                if (!isRepeat)
                {
                    ToggleSelectedRow();
                }

                return true;
            }

            if (MatchesListShortcut(ListShortcutIgnore, winModifiers, virtualKey))
            {
                if (!isRepeat)
                {
                    IgnoreOrCancelSelectedRow();
                }

                return true;
            }

            return false;
        }

        private void ToggleSelectedRow()
        {
            MaterialRow row = _selectedRow;
            if (row == null)
            {
                return;
            }

            if (_showIgnored)
            {
                int index = _ignoredRows.IndexOf(row);
                if (index < 0)
                {
                    return;
                }

                RestoreIgnoredMain(row, true);
                SelectRowAt(_ignoredRows, index);
            }
            else
            {
                int index = _rows.IndexOf(row);
                if (index < 0)
                {
                    return;
                }

                ToggleMainRow(row);
                SelectRowAt(_rows, index);
            }
        }

        private void IgnoreOrCancelSelectedRow()
        {
            MaterialRow row = _selectedRow;
            if (row == null)
            {
                return;
            }

            if (_showIgnored)
            {
                int index = _ignoredRows.IndexOf(row);
                if (index < 0)
                {
                    return;
                }

                RestoreIgnoredMain(row, false);
                SelectRowAt(_ignoredRows, index);
            }
            else
            {
                int index = _rows.IndexOf(row);
                if (index < 0)
                {
                    return;
                }

                IgnoreMainRow(row);
                SelectRowAt(_rows, index);
            }
        }

        private void IgnoreMainRow(MaterialRow row)
        {
            var ghost = _rows.Contains(row) ? PrepareRowGhost(row, _rowsList) : null;
            if (MaterialQueue.IgnoreRow(_rows, _ignoredRows, row))
            {
                PersistProgress();
                UpdateChrome();
                RunRowGhostAnimation(ghost, false);
            }
            else
            {
                DiscardRowGhost(ghost);
            }
        }

        private void ToggleMainRow(MaterialRow row)
        {
            var checkGhost = !row.IsChecked ? PrepareRowGhost(row, _rowsList) : null;
            MaterialQueue.ToggleAndMoveToEnd(_rows, row);
            PersistProgress();
            UpdateChrome();
            if (checkGhost != null)
            {
                RunRowGhostAnimation(checkGhost, true);
            }
        }

        private void RestoreIgnoredMain(MaterialRow row, bool asChecked)
        {
            var ghost = _ignoredRows.Contains(row) ? PrepareRowGhost(row, _ignoredList) : null;
            if (MaterialQueue.RestoreIgnoredRow(_ignoredRows, _rows, row, asChecked))
            {
                MaterialQueue.SortByTotalDescending(_rows, null);
                _scrollMainToTop = true;
                PersistProgress();
                UpdateChrome();
                RunRowGhostAnimation(ghost, asChecked);
            }
            else
            {
                DiscardRowGhost(ghost);
            }
        }

        // ---- Folder and file commands -------------------------------------------------

        private void OnChooseFolderClick(object sender, RoutedEventArgs e)
        {
            ChooseFolder();
        }

        private void ChooseFolder()
        {
            CloseFilePopup();
            HideConfirmReset(false);
            try
            {
                string initial = !string.IsNullOrWhiteSpace(_folder) && Directory.Exists(_folder) ? _folder : null;
                string chosen = FolderPicker.PickFolder(this, initial);
                if (string.IsNullOrWhiteSpace(chosen))
                {
                    return;
                }

                string preferred = PathEquals(chosen, _folder) && _currentFile != null
                    ? _currentFile.FullPath
                    : null;
                OpenFolder(chosen, preferred);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "无法打开文件夹选择窗口：\n" + ex.Message, "材料小屏",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OnRefreshClick(object sender, RoutedEventArgs e)
        {
            UpdateAndSortCurrent();
        }

        private void UpdateAndSortCurrent()
        {
            if (string.IsNullOrWhiteSpace(_folder))
            {
                return;
            }

            CloseFilePopup();
            string preferred = _currentFile != null ? _currentFile.FullPath : null;
            OpenFolder(_folder, preferred);
            if (_parsed == null)
            {
                return;
            }

            MaterialQueue.SortByTotalDescending(_rows, _ignoredRows);
            PersistProgress();
            UpdateChrome();
            ScrollActiveListToTop();
        }

        private void RefreshCurrentFolder()
        {
            if (string.IsNullOrWhiteSpace(_folder))
            {
                return;
            }

            string preferred = _currentFile != null ? _currentFile.FullPath : null;
            OpenFolder(_folder, preferred);
        }

        private void OnPinClick(object sender, RoutedEventArgs e)
        {
            _state.Topmost = !_state.Topmost;
            ApplyPinState();
        }

        private void TogglePinFromHotkey()
        {
            bool hasWindow = _hotkeyWindowHandle != IntPtr.Zero;
            bool shouldDismiss = hasWindow
                ? (_state.Topmost && IsVisible && WindowState != WindowState.Minimized)
                : _state.Topmost;
            if (shouldDismiss)
            {
                _state.Topmost = false;
                ApplyPinState();
                if (hasWindow)
                {
                    WindowState = WindowState.Minimized;
                }

                return;
            }

            _state.Topmost = true;
            ApplyPinState();

            // The hotkey only fires after a window handle exists. The guard keeps the
            // headless UI smoke tests from creating a real on-screen window.
            if (hasWindow)
            {
                if (!IsVisible)
                {
                    Show();
                }

                if (WindowState == WindowState.Minimized)
                {
                    WindowState = WindowState.Normal;
                }

                Activate();
                // Reassert after activation because foreground switches can disturb z-order.
                Topmost = true;
            }
        }

        private void ApplyPinState()
        {
            Topmost = _state.Topmost;
            if (_pinButton == null || _pinIconPath == null)
            {
                return;
            }

            _pinButton.Tag = _state.Topmost ? "active" : null;
            if (_pinIconRotation != null)
            {
                _pinIconRotation.Angle = _state.Topmost ? 90 : 0;
            }

            _pinIconPath.SetResourceReference(
                System.Windows.Shapes.Shape.FillProperty,
                _state.Topmost ? "UiTextAccentBrush" : "UiTextInkSoftBrush");
            _pinButton.ToolTip = _state.Topmost
                ? "已固定在最前 · 点击取消固定"
                : "固定在最前（窗口化或无边框全屏游戏时对照材料）";
            AutomationProperties.SetName(_pinButton, _state.Topmost ? "取消窗口置顶" : "将窗口固定在最前");
        }

        private uint CurrentHotkeyModifiers
        {
            get { return HotkeyConfig.NormalizeModifiers(_state.PinHotkeyModifiers); }
        }

        private int CurrentHotkeyVirtualKey
        {
            get { return HotkeyConfig.NormalizeVirtualKey(_state.PinHotkeyKey); }
        }

        private static string ListShortcutTitle(int index)
        {
            switch (index)
            {
                case ListShortcutSelectPrevious: return "选中上一项";
                case ListShortcutSelectNext: return "选中下一项";
                case ListShortcutCheck: return "打勾 / 取消勾选";
                case ListShortcutIgnore: return "忽略 / 取消忽略";
                default: return "列表操作";
            }
        }

        private static string ListShortcutToolTip(int index)
        {
            switch (index)
            {
                case ListShortcutSelectPrevious: return "在当前列表中选中上一项";
                case ListShortcutSelectNext: return "在当前列表中选中下一项";
                case ListShortcutCheck: return "主列表里打勾或取消勾选；忽略列表里打勾并放回主列表";
                case ListShortcutIgnore: return "主列表里忽略当前项；忽略列表里取消忽略";
                default: return string.Empty;
            }
        }

        private int ListShortcutKey(int index)
        {
            switch (index)
            {
                case ListShortcutSelectPrevious:
                    return HotkeyConfig.NormalizeListVirtualKey(_state.ListUpKey, HotkeyConfig.DefaultListUpKey);
                case ListShortcutSelectNext:
                    return HotkeyConfig.NormalizeListVirtualKey(_state.ListDownKey, HotkeyConfig.DefaultListDownKey);
                case ListShortcutCheck:
                    return HotkeyConfig.NormalizeListVirtualKey(_state.ListCheckKey, HotkeyConfig.DefaultListCheckKey);
                case ListShortcutIgnore:
                    return HotkeyConfig.NormalizeListVirtualKey(_state.ListIgnoreKey, HotkeyConfig.DefaultListIgnoreKey);
                default:
                    return 0;
            }
        }

        private uint ListShortcutModifiers(int index)
        {
            switch (index)
            {
                case ListShortcutSelectPrevious:
                    return HotkeyConfig.NormalizeModifiers(_state.ListUpModifiers);
                case ListShortcutSelectNext:
                    return HotkeyConfig.NormalizeModifiers(_state.ListDownModifiers);
                case ListShortcutCheck:
                    return HotkeyConfig.NormalizeModifiers(_state.ListCheckModifiers);
                case ListShortcutIgnore:
                    return HotkeyConfig.NormalizeModifiers(_state.ListIgnoreModifiers);
                default:
                    return 0;
            }
        }

        private void StoreListShortcut(int index, uint modifiers, int virtualKey)
        {
            switch (index)
            {
                case ListShortcutSelectPrevious:
                    _state.ListUpModifiers = (int)modifiers;
                    _state.ListUpKey = virtualKey;
                    break;
                case ListShortcutSelectNext:
                    _state.ListDownModifiers = (int)modifiers;
                    _state.ListDownKey = virtualKey;
                    break;
                case ListShortcutCheck:
                    _state.ListCheckModifiers = (int)modifiers;
                    _state.ListCheckKey = virtualKey;
                    break;
                case ListShortcutIgnore:
                    _state.ListIgnoreModifiers = (int)modifiers;
                    _state.ListIgnoreKey = virtualKey;
                    break;
            }
        }

        private void UpdateListShortcutUi()
        {
            if (_listShortcutButtons == null)
            {
                return;
            }

            for (int i = 0; i < _listShortcutButtons.Length; i++)
            {
                if (_listShortcutCaptureIndex == i)
                {
                    _listShortcutBadges[i].SetResourceReference(Border.BackgroundProperty, "UiAccentSoftBrush");
                    _listShortcutBadges[i].SetResourceReference(Border.BorderBrushProperty, "UiAccentBorderBrush");
                    _listShortcutKeyTexts[i].Text = "请按键…";
                    SetThemedForeground(_listShortcutKeyTexts[i], TextBlock.ForegroundProperty, Palette.Accent);
                }
                else
                {
                    _listShortcutBadges[i].SetResourceReference(Border.BackgroundProperty, "UiNavTrackBrush");
                    _listShortcutBadges[i].SetResourceReference(Border.BorderBrushProperty, "UiBorderBrush");
                    _listShortcutKeyTexts[i].Text = HotkeyConfig.FormatListShortcut(
                        ListShortcutModifiers(i), ListShortcutKey(i));
                    SetThemedForeground(_listShortcutKeyTexts[i], TextBlock.ForegroundProperty, Palette.Ink);
                }
            }
        }

        private void OnListShortcutRowClick(object sender, RoutedEventArgs e)
        {
            Button button = sender as Button;
            if (button == null || !(button.Tag is int))
            {
                return;
            }

            BeginListShortcutCapture((int)button.Tag);
        }

        private void BeginListShortcutCapture(int index)
        {
            if (_hotkeyCapturing)
            {
                CancelHotkeyCapture();
            }

            if (_listShortcutCaptureIndex == index)
            {
                CancelListShortcutCapture();
                return;
            }

            _listShortcutCaptureIndex = index;
            UpdateListShortcutUi();
            SetHotkeyStatus("正在设置列表快捷键：按下新的按键组合，按 Esc 退出。", Palette.Muted);
            if (index >= 0 && index < _listShortcutButtons.Length)
            {
                _listShortcutButtons[index].Focus();
            }
        }

        private void ResetListShortcutCapture()
        {
            if (_listShortcutCaptureIndex < 0)
            {
                return;
            }

            _listShortcutCaptureIndex = -1;
            UpdateListShortcutUi();
        }

        private void CancelListShortcutCapture()
        {
            int index = _listShortcutCaptureIndex;
            if (index < 0)
            {
                return;
            }

            _listShortcutCaptureIndex = -1;
            UpdateListShortcutUi();
            SetHotkeyStatus("已取消修改，当前快捷键：" +
                            HotkeyConfig.FormatListShortcut(ListShortcutModifiers(index), ListShortcutKey(index)),
                Palette.Muted);
            if (index < _listShortcutButtons.Length)
            {
                _listShortcutButtons[index].Focus();
            }
        }

        private bool HandleListShortcutCaptureInput(Key key, ModifierKeys modifiers)
        {
            int index = _listShortcutCaptureIndex;
            if (index < 0)
            {
                return false;
            }

            if (key == Key.Escape)
            {
                CancelListShortcutCapture();
                return true;
            }

            if (key == Key.None || IsHotkeyModifierKey(key))
            {
                return true;
            }

            if ((modifiers & ModifierKeys.Windows) != 0)
            {
                SetHotkeyStatus("暂不支持 Win 键组合，换一个试试。", Palette.WarningText);
                return true;
            }

            if (key == Key.DeadCharProcessed || key == Key.ImeProcessed)
            {
                SetHotkeyStatus("这个按键不支持，换一个试试。", Palette.WarningText);
                return true;
            }

            int virtualKey = KeyInterop.VirtualKeyFromKey(key);
            if (virtualKey <= 0)
            {
                SetHotkeyStatus("这个按键不支持，换一个试试。", Palette.WarningText);
                return true;
            }

            uint winModifiers = (uint)(modifiers & (ModifierKeys.Alt | ModifierKeys.Control | ModifierKeys.Shift));
            for (int i = 0; i < ListShortcutCount; i++)
            {
                if (i == index)
                {
                    continue;
                }

                if (ListShortcutKey(i) == virtualKey && ListShortcutModifiers(i) == winModifiers)
                {
                    SetHotkeyStatus("这个按键已经用于“" + ListShortcutTitle(i) + "”，换一个试试。",
                        Palette.WarningText);
                    return true;
                }
            }

            if (virtualKey == CurrentHotkeyVirtualKey && winModifiers == CurrentHotkeyModifiers)
            {
                SetHotkeyStatus("这个按键已经用于全局“显示并置顶”，换一个试试。", Palette.WarningText);
                return true;
            }

            StoreListShortcut(index, winModifiers, virtualKey);
            _listShortcutCaptureIndex = -1;
            SaveStateSafe();
            UpdateListShortcutUi();
            SetHotkeyStatus("已保存列表快捷键：" +
                            HotkeyConfig.FormatListShortcut(winModifiers, virtualKey), Palette.Accent);
            if (index < _listShortcutButtons.Length)
            {
                _listShortcutButtons[index].Focus();
            }

            return true;
        }

        private void OnRestoreDefaultListShortcutsClick(object sender, RoutedEventArgs e)
        {
            if (_hotkeyCapturing)
            {
                CancelHotkeyCapture();
            }

            ResetListShortcutCapture();
            _state.ListUpModifiers = 0;
            _state.ListUpKey = HotkeyConfig.DefaultListUpKey;
            _state.ListDownModifiers = 0;
            _state.ListDownKey = HotkeyConfig.DefaultListDownKey;
            _state.ListCheckModifiers = 0;
            _state.ListCheckKey = HotkeyConfig.DefaultListCheckKey;
            _state.ListIgnoreModifiers = 0;
            _state.ListIgnoreKey = HotkeyConfig.DefaultListIgnoreKey;
            SaveStateSafe();
            UpdateListShortcutUi();
            SetHotkeyStatus("已恢复默认列表快捷键：↑ ↓ → ←", Palette.Accent);
        }

        private void OnSettingsClick(object sender, RoutedEventArgs e)
        {
            CloseFilePopup();
            HideConfirmReset(false);
            _hotkeyCapturing = false;
            ResetListShortcutCapture();
            UpdateHotkeyUi();
            SetHotkeyStatus(
                string.IsNullOrEmpty(_hotkeyRegistrationError) ? "按 Esc 可以返回主界面。" : _hotkeyRegistrationError,
                string.IsNullOrEmpty(_hotkeyRegistrationError) ? Palette.Muted : Palette.WarningText);
            _settingsOverlay.Visibility = Visibility.Visible;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate
            {
                _settingsBackButton.Focus();
            }));
        }

        private void OnSettingsBackClick(object sender, RoutedEventArgs e)
        {
            CloseSettings();
        }

        private void CloseSettings()
        {
            if (_hotkeyCapturing)
            {
                CancelHotkeyCapture();
            }

            ResetListShortcutCapture();
            _settingsOverlay.Visibility = Visibility.Collapsed;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate
            {
                _settingsButton.Focus();
            }));
        }

        private void OnHotkeyCaptureClick(object sender, RoutedEventArgs e)
        {
            if (_hotkeyCapturing)
            {
                CancelHotkeyCapture();
                return;
            }

            // Suspend the old global hotkey while recording so pressing it can be captured safely.
            ResetListShortcutCapture();
            UnregisterCurrentHotkey();
            _hotkeyCapturing = true;
            UpdateHotkeyUi();
            SetHotkeyStatus("正在设置：按下新的按键组合，按 Esc 退出。", Palette.Muted);
            _hotkeyCaptureButton.Focus();
        }

        private void OnRestoreDefaultHotkeyClick(object sender, RoutedEventArgs e)
        {
            ResetListShortcutCapture();
            _hotkeyCapturing = false;
            ApplyHotkey(0, HotkeyConfig.DefaultVirtualKey, true);
        }

        private void CancelHotkeyCapture()
        {
            if (!_hotkeyCapturing)
            {
                return;
            }

            _hotkeyCapturing = false;
            string error;
            if (TryRegisterHotkey(CurrentHotkeyModifiers, CurrentHotkeyVirtualKey, out error))
            {
                _hotkeyRegistrationError = null;
                SetHotkeyStatus("已取消修改，当前快捷键：" +
                                HotkeyConfig.Format(CurrentHotkeyModifiers, CurrentHotkeyVirtualKey), Palette.Muted);
            }
            else
            {
                _hotkeyRegistrationError = error;
                SetHotkeyStatus(error, Palette.WarningText);
            }

            UpdateHotkeyUi();
            _hotkeyCaptureButton.Focus();
        }

        /// <summary>Handles the key pressed while recording. Returns true when the key is consumed.</summary>
        private bool HandleHotkeyCaptureInput(Key key, ModifierKeys modifiers)
        {
            if (key == Key.Escape)
            {
                CancelHotkeyCapture();
                return true;
            }

            if (key == Key.None || IsHotkeyModifierKey(key))
            {
                return true;
            }

            if ((modifiers & ModifierKeys.Windows) != 0)
            {
                SetHotkeyStatus("暂不支持 Win 键组合，换一个试试。", Palette.WarningText);
                return true;
            }

            if (key == Key.DeadCharProcessed || key == Key.ImeProcessed)
            {
                SetHotkeyStatus("这个按键不支持，换一个试试。", Palette.WarningText);
                return true;
            }

            int virtualKey = KeyInterop.VirtualKeyFromKey(key);
            if (virtualKey <= 0)
            {
                SetHotkeyStatus("这个按键不支持，换一个试试。", Palette.WarningText);
                return true;
            }

            uint winModifiers = (uint)(modifiers & (ModifierKeys.Alt | ModifierKeys.Control | ModifierKeys.Shift));
            ApplyHotkey(winModifiers, virtualKey, false);
            return true;
        }

        private static bool IsHotkeyModifierKey(Key key)
        {
            return key == Key.LeftAlt || key == Key.RightAlt ||
                   key == Key.LeftCtrl || key == Key.RightCtrl ||
                   key == Key.LeftShift || key == Key.RightShift ||
                   key == Key.LWin || key == Key.RWin ||
                   key == Key.System;
        }

        private void ApplyHotkey(uint modifiers, int virtualKey, bool restoredDefault)
        {
            uint oldModifiers = CurrentHotkeyModifiers;
            int oldVirtualKey = CurrentHotkeyVirtualKey;
            string error;
            if (TryRegisterHotkey(modifiers, virtualKey, out error))
            {
                _hotkeyRegistrationError = null;
                _state.PinHotkeyModifiers = (int)modifiers;
                _state.PinHotkeyKey = virtualKey;
                _hotkeyCapturing = false;
                SaveStateSafe();
                UpdateHotkeyUi();
                SetHotkeyStatus(
                    (restoredDefault ? "已恢复默认快捷键：" : "已保存快捷键：") +
                    HotkeyConfig.Format(modifiers, virtualKey),
                    Palette.Accent);
                return;
            }

            string fallbackError;
            TryRegisterHotkey(oldModifiers, oldVirtualKey, out fallbackError);
            _hotkeyRegistrationError = string.IsNullOrEmpty(fallbackError) ? null : fallbackError;
            _hotkeyCapturing = false;
            UpdateHotkeyUi();
            SetHotkeyStatus(
                error + " 已保留原快捷键 " + HotkeyConfig.Format(oldModifiers, oldVirtualKey) + "。",
                Palette.WarningText);
        }

        private bool TryRegisterHotkey(uint modifiers, int virtualKey, out string error)
        {
            UnregisterCurrentHotkey();
            error = null;
            if (_hotkeyWindowHandle == IntPtr.Zero)
            {
                // Headless UI tests have no HWND yet; SourceInitialized registers the saved key.
                return true;
            }

            if (GlobalHotkey.RegisterHotKey(_hotkeyWindowHandle, PinHotkeyId, modifiers, (uint)virtualKey))
            {
                _hotkeyRegistered = true;
                return true;
            }

            error = GlobalHotkey.GetRegistrationError(Marshal.GetLastWin32Error());
            return false;
        }

        private void UnregisterCurrentHotkey()
        {
            if (_hotkeyRegistered && _hotkeyWindowHandle != IntPtr.Zero)
            {
                GlobalHotkey.UnregisterHotKey(_hotkeyWindowHandle, PinHotkeyId);
            }

            _hotkeyRegistered = false;
        }

        private void UpdateHotkeyUi()
        {
            if (_hotkeyCaptureButton == null || _hotkeyKeyBadge == null)
            {
                return;
            }

            if (_hotkeyCapturing)
            {
                _hotkeyHintText.Text = "现在按下新的快捷键，按 Esc 退出";
                SetThemedForeground(_hotkeyHintText, TextBlock.ForegroundProperty, Palette.Accent);
                _hotkeyKeyText.Text = "请按键…";
                SetThemedForeground(_hotkeyKeyText, TextBlock.ForegroundProperty, Palette.Accent);
                _hotkeyKeyBadge.SetResourceReference(Border.BackgroundProperty, "UiAccentSoftBrush");
                _hotkeyKeyBadge.SetResourceReference(Border.BorderBrushProperty, "UiAccentBorderBrush");
            }
            else
            {
                _hotkeyHintText.Text = "点击这里，然后按下新的快捷键";
                SetThemedForeground(_hotkeyHintText, TextBlock.ForegroundProperty, Palette.Muted);
                _hotkeyKeyText.Text = HotkeyConfig.Format(CurrentHotkeyModifiers, CurrentHotkeyVirtualKey);
                SetThemedForeground(_hotkeyKeyText, TextBlock.ForegroundProperty, Palette.Ink);
                _hotkeyKeyBadge.SetResourceReference(Border.BackgroundProperty, "UiNavTrackBrush");
                _hotkeyKeyBadge.SetResourceReference(Border.BorderBrushProperty, "UiBorderBrush");
            }
        }

        private void SetHotkeyStatus(string message, Brush color)
        {
            if (_hotkeyStatusText == null)
            {
                return;
            }

            _hotkeyStatusText.Text = message;
            SetThemedForeground(_hotkeyStatusText, TextBlock.ForegroundProperty, color);
        }

        private void OnEmptyActionClick(object sender, RoutedEventArgs e)
        {
            if (_emptyKind == EmptyKind.ParseError)
            {
                RefreshCurrentFolder();
            }
            else if (_emptyKind == EmptyKind.MainEmpty)
            {
                SwitchView(true);
            }
            else if (_emptyKind == EmptyKind.IgnoreEmpty)
            {
                SwitchView(false);
            }
            else
            {
                ChooseFolder();
            }
        }

        private void OnMainTabClick(object sender, RoutedEventArgs e)
        {
            SwitchView(false);
        }

        private void OnIgnoreTabClick(object sender, RoutedEventArgs e)
        {
            SwitchView(true);
        }

        private void SwitchView(bool showIgnored)
        {
            if (showIgnored && _parsed == null)
            {
                return;
            }

            if (_showIgnored == showIgnored)
            {
                return;
            }

            CloseFilePopup();
            ClearSelectedRow();
            _showIgnored = showIgnored;
            UpdateNavigation();
            UpdateListView();
            UpdateHint();

            if (!_showIgnored && _scrollMainToTop)
            {
                _scrollMainToTop = false;
                ScrollRowsToTop();
            }
        }

        private void OnFileButtonClick(object sender, RoutedEventArgs e)
        {
            if (_files.Count == 0)
            {
                return;
            }

            if (_filePopup != null && _filePopup.IsOpen)
            {
                CloseFilePopup();
                return;
            }

            ShowFilePopup();
        }

        private void ShowFilePopup()
        {
            Popup popup = CreateFilePopup();
            popup.IsOpen = true;
        }

        private Popup CreateFilePopup()
        {
            double contentWidth = Math.Max(300, _fileButton.ActualWidth);
            Popup popup = new Popup
            {
                PlacementTarget = _fileButton,
                Placement = PlacementMode.Bottom,
                VerticalOffset = 4,
                HorizontalOffset = -16,
                AllowsTransparency = true,
                StaysOpen = true,
                PopupAnimation = PopupAnimation.Fade,
                Focusable = false
            };

            Grid root = new Grid
            {
                Width = contentWidth + 32,
                Background = Brushes.Transparent
            };
            // The dropdown is hosted in a separate popup tree, so give it the same
            // replaceable theme dictionary as the main window.
            root.Resources = Resources;

            Border shadow = new Border
            {
                CornerRadius = new CornerRadius(14),
                Margin = new Thickness(16, 0, 16, 16),
                Effect = new DropShadowEffect
                {
                    BlurRadius = 24,
                    ShadowDepth = 6,
                    Direction = 270,
                    Opacity = 0.20,
                    Color = (Color)ColorConverter.ConvertFromString("#1B2A23")
                }
            };
            shadow.SetResourceReference(Border.BackgroundProperty, "UiSurfaceBrush");
            root.Children.Add(shadow);

            Border surface = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(6, 4, 6, 6),
                Margin = new Thickness(16, 0, 16, 16),
                Width = contentWidth
            };
            surface.SetResourceReference(Border.BackgroundProperty, "UiSurfaceBrush");
            surface.SetResourceReference(Border.BorderBrushProperty, "UiBorderBrush");
            StackPanel body = new StackPanel();
            TextBlock header = MakeText(
                "共 " + _files.Count.ToString(CultureInfo.InvariantCulture) + " 份材料清单 · 最近修改优先",
                10.5, Palette.Muted, FontWeights.Normal, UiFont);
            header.Margin = new Thickness(10, 6, 10, 6);
            body.Children.Add(header);

            ScrollViewer scroll = new ScrollViewer
            {
                MaxHeight = 276,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Focusable = false
            };
            scroll.Resources.Add(typeof(ScrollBar), new Style(typeof(ScrollBar), StyleOf("ThinScrollBarStyle")));
            StackPanel options = new StackPanel();

            foreach (MaterialFileEntry entry in _files)
            {
                MaterialFileEntry captured = entry;
                bool active = _currentFile != null && PathEquals(entry.FullPath, _currentFile.FullPath);
                FileDisplayInfo display = BuildFileDisplayInfo(entry);
                Button option = new Button
                {
                    Style = StyleOf("PopupOptionStyle"),
                    Margin = new Thickness(0, 1, 0, 1),
                    ToolTip = entry.Name
                };
                option.SetResourceReference(Control.BackgroundProperty,
                    active ? "UiAccentSoftBrush" : "UiTransparentBrush");
                AutomationProperties.SetName(option, "选择投影 " + display.Title);

                Grid optionGrid = new Grid();
                optionGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                optionGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                StackPanel textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                TextBlock nameText = MakeText(display.Title, 12.2, active ? Palette.Accent : Palette.Ink, FontWeights.SemiBold, UiFont);
                nameText.TextTrimming = TextTrimming.CharacterEllipsis;
                textStack.Children.Add(nameText);

                TextBlock metaText = MakeText(display.Meta, 10.5, Palette.Muted, FontWeights.Normal, UiFont);
                metaText.Margin = new Thickness(0, 3, 0, 0);
                metaText.TextTrimming = TextTrimming.CharacterEllipsis;
                textStack.Children.Add(metaText);
                Grid.SetColumn(textStack, 0);
                optionGrid.Children.Add(textStack);

                if (active)
                {
                    TextBlock activeCheck = MakeGlyph(GlyphCheck, 12, Palette.Accent);
                    activeCheck.Margin = new Thickness(10, 0, 2, 0);
                    Grid.SetColumn(activeCheck, 1);
                    optionGrid.Children.Add(activeCheck);
                }

                option.Content = optionGrid;
                option.Click += delegate
                {
                    CloseFilePopup();
                    SelectFile(captured, true);
                };
                options.Children.Add(option);
            }

            scroll.Content = options;
            body.Children.Add(scroll);
            surface.Child = body;
            root.Children.Add(surface);
            popup.Child = root;
            _filePopup = popup;
            return popup;
        }

        private sealed class FileDisplayInfo
        {
            public string Title;
            public string Meta;
        }

        private static FileDisplayInfo BuildFileDisplayInfo(MaterialFileEntry entry)
        {
            FileDisplayInfo info = new FileDisplayInfo();
            try
            {
                ParsedMaterialList parsed = MaterialListParser.ParseFile(entry.FullPath);
                info.Title = string.IsNullOrWhiteSpace(parsed.Title) ? entry.Name : parsed.Title.Trim();
                info.Meta = parsed.Items.Count.ToString(CultureInfo.InvariantCulture) + " 项  ·  修改于 " +
                            entry.LastWriteTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            }
            catch
            {
                info.Title = entry.Name;
                info.Meta = "暂时无法读取  ·  修改于 " +
                            entry.LastWriteTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            }

            return info;
        }

        private void CloseFilePopup()
        {
            if (_filePopup != null && _filePopup.IsOpen)
            {
                _filePopup.IsOpen = false;
            }
        }

        private void OnTitleBarMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left || e.LeftButton != MouseButtonState.Pressed)
            {
                return;
            }

            try
            {
                DragMove();
            }
            catch (InvalidOperationException)
            {
                // DragMove needs a shown window and a pressed primary button. The offscreen
                // UI tests exercise the same header without creating an on-screen window.
            }

            e.Handled = true;
        }

        private void OnMinimizeClick(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void OnWindowPreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (_filePopup == null || !_filePopup.IsOpen)
            {
                return;
            }

            DependencyObject source = e.OriginalSource as DependencyObject;
            if (source != null && IsDescendantOf(source, _fileButton))
            {
                return;
            }

            CloseFilePopup();
        }

        private static bool IsDescendantOf(DependencyObject source, DependencyObject ancestor)
        {
            DependencyObject current = source;
            while (current != null)
            {
                if (ReferenceEquals(current, ancestor))
                {
                    return true;
                }

                if (current is Visual || current is System.Windows.Media.Media3D.Visual3D)
                {
                    current = VisualTreeHelper.GetParent(current);
                }
                else
                {
                    current = LogicalTreeHelper.GetParent(current);
                }
            }

            return false;
        }

        private void OnWindowDeactivated(object sender, EventArgs e)
        {
            CloseFilePopup();
        }

        // ---- Queue interaction --------------------------------------------------------

        private void OnMainListPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left)
            {
                return;
            }

            SelectRowFromMouseSource(e.OriginalSource as DependencyObject, _rows);
        }

        private void OnIgnoredListPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left)
            {
                return;
            }

            SelectRowFromMouseSource(e.OriginalSource as DependencyObject, _ignoredRows);
        }

        private void SelectRowFromMouseSource(DependencyObject source, ObservableCollection<MaterialRow> rows)
        {
            if (source == null || rows == null || FindAncestor<ButtonBase>(source) != null)
            {
                return;
            }

            DependencyObject current = source;
            while (current != null)
            {
                FrameworkElement element = current as FrameworkElement;
                if (element != null)
                {
                    MaterialRow row = element.DataContext as MaterialRow;
                    if (row != null && rows.Contains(row))
                    {
                        SetSelectedRow(row, false);
                        return;
                    }
                }

                current = current is Visual || current is System.Windows.Media.Media3D.Visual3D
                    ? VisualTreeHelper.GetParent(current)
                    : LogicalTreeHelper.GetParent(current);
            }
        }

        private void OnMainRowButtonClick(object sender, RoutedEventArgs e)
        {
            ButtonBase button = FindAncestor<ButtonBase>(e.OriginalSource as DependencyObject);
            if (button == null)
            {
                return;
            }

            MaterialRow row = button.DataContext as MaterialRow;
            if (row == null || !_rows.Contains(row))
            {
                return;
            }

            string action = button.Tag as string;
            if (action == "ignore")
            {
                IgnoreMainRow(row);
                return;
            }

            if (action != "toggle")
            {
                return;
            }

            ToggleMainRow(row);
        }

        private void OnIgnoredRowButtonClick(object sender, RoutedEventArgs e)
        {
            ButtonBase button = FindAncestor<ButtonBase>(e.OriginalSource as DependencyObject);
            if (button == null)
            {
                return;
            }

            MaterialRow row = button.DataContext as MaterialRow;
            string action = button.Tag as string;
            if (row == null || !_ignoredRows.Contains(row))
            {
                return;
            }

            if (action != "restore-checked" && action != "restore-unchecked")
            {
                return;
            }

            bool asChecked = action == "restore-checked";
            RestoreIgnoredMain(row, asChecked);
        }

        private static T FindAncestor<T>(DependencyObject source) where T : DependencyObject
        {
            DependencyObject current = source;
            while (current != null && !(current is T))
            {
                if (current is Visual || current is System.Windows.Media.Media3D.Visual3D)
                {
                    current = VisualTreeHelper.GetParent(current);
                }
                else
                {
                    current = LogicalTreeHelper.GetParent(current);
                }
            }

            return current as T;
        }

        // ---- Reset confirmation -------------------------------------------------------

        private void OnResetClick(object sender, RoutedEventArgs e)
        {
            CloseFilePopup();
            if (_parsed == null || MaterialQueue.MatchesSourceState(_rows, _ignoredRows, _parsed))
            {
                return;
            }

            ShowConfirmReset();
        }

        private void ShowConfirmReset()
        {
            _confirmOverlay.Visibility = Visibility.Visible;
            _confirmOverlay.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(130)));
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(delegate
            {
                _confirmCancelButton.Focus();
            }));
        }

        private void HideConfirmReset(bool restoreFocus)
        {
            if (_confirmOverlay == null || _confirmOverlay.Visibility != Visibility.Visible)
            {
                return;
            }

            _confirmOverlay.BeginAnimation(OpacityProperty, null);
            _confirmOverlay.Opacity = 1;
            _confirmOverlay.Visibility = Visibility.Collapsed;
            if (restoreFocus)
            {
                if (_resetButton.IsEnabled)
                {
                    _resetButton.Focus();
                }
                else
                {
                    _folderButton.Focus();
                }
            }
        }

        private void OnConfirmCancelClick(object sender, RoutedEventArgs e)
        {
            HideConfirmReset(true);
        }

        private void OnConfirmOverlayMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (ReferenceEquals(e.OriginalSource, _confirmOverlay))
            {
                HideConfirmReset(true);
            }
        }

        private void OnConfirmResetClick(object sender, RoutedEventArgs e)
        {
            if (_currentFile == null || _parsed == null)
            {
                HideConfirmReset(true);
                return;
            }

            ObservableCollection<MaterialRow> fresh = MaterialQueue.BuildFreshRows(_parsed);
            ReplaceRows(fresh);
            _ignoredRows.Clear();
            _showIgnored = false;
            _scrollMainToTop = false;
            _state.Files.Remove(StateStore.PathKey(_currentFile.FullPath));
            SaveStateSafe();
            UpdateChrome();
            HideConfirmReset(true);
            ScrollRowsToTop();
        }

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (_hotkeyCapturing)
            {
                Key capturedKey = e.Key == Key.System ? e.SystemKey : e.Key;
                HandleHotkeyCaptureInput(capturedKey, Keyboard.Modifiers);
                e.Handled = true;
                return;
            }

            if (_listShortcutCaptureIndex >= 0)
            {
                Key capturedKey = e.Key == Key.System ? e.SystemKey : e.Key;
                HandleListShortcutCaptureInput(capturedKey, Keyboard.Modifiers);
                e.Handled = true;
                return;
            }

            if (_settingsOverlay != null && _settingsOverlay.Visibility == Visibility.Visible)
            {
                if (e.Key == Key.Escape)
                {
                    CloseSettings();
                    e.Handled = true;
                }

                return;
            }

            bool filePopupOpen = _filePopup != null && _filePopup.IsOpen;
            bool confirmOpen = _confirmOverlay != null && _confirmOverlay.Visibility == Visibility.Visible;
            if (!filePopupOpen && !confirmOpen)
            {
                Key shortcutKey = e.Key == Key.System ? e.SystemKey : e.Key;
                if (HandleListShortcutInput(shortcutKey, Keyboard.Modifiers, e.IsRepeat))
                {
                    e.Handled = true;
                    return;
                }
            }

            if (e.Key != Key.Escape)
            {
                return;
            }

            if (_filePopup != null && _filePopup.IsOpen)
            {
                CloseFilePopup();
                e.Handled = true;
            }
            else if (_confirmOverlay != null && _confirmOverlay.Visibility == Visibility.Visible)
            {
                HideConfirmReset(true);
                e.Handled = true;
            }
        }
    }
}
