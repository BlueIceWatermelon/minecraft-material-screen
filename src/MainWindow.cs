using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Shapes;

namespace MaterialScreen
{
    public sealed partial class MainWindow : Window
    {
        private const string GlyphRefresh = "\uE72C";
        private const string GlyphFolder = "\uE8B7";
        private const string GlyphFile = "\uE8A5";
        private const string GlyphChevronDown = "\uE70D";
        private const string GlyphCheck = "\uE73E";
        private const string GlyphError = "\uE783";
        private const string GlyphDocument = "\uE8A5";
        private const string GlyphEmptyFolder = "\uE838";
        private const string GlyphSettings = "\uE713";
        private const string GlyphBack = "\uE72B";
        private const string GlyphMinimize = "\uE921";
        private const string GlyphClose = "\uE8BB";
        private const int ListShortcutSelectPrevious = 0;
        private const int ListShortcutSelectNext = 1;
        private const int ListShortcutCheck = 2;
        private const int ListShortcutIgnore = 3;
        private const int ListShortcutCount = 4;
        private const double DefaultWindowWidth = 510;
        private const double DefaultWindowHeight = 813;
        private const double MinimumWindowWidth = 480;
        private const double MinimumWindowHeight = 660;

        private static readonly FontFamily UiFont = new FontFamily("Microsoft YaHei UI");
        private static readonly FontFamily NumberFont = new FontFamily("Bahnschrift");
        private static readonly FontFamily IconFont = new FontFamily("Segoe MDL2 Assets");

        private static class Palette
        {
            public static readonly SolidColorBrush Ink = Make("#203028");
            public static readonly SolidColorBrush InkSoft = Make("#3A4A41");
            public static readonly SolidColorBrush Muted = Make("#7B8278");
            public static readonly SolidColorBrush Faint = Make("#999B91");
            public static readonly SolidColorBrush Accent = Make("#2F6B54");
            public static readonly SolidColorBrush IgnoredText = Make("#766B5B");
            public static readonly SolidColorBrush Error = Make("#A2543D");
            public static readonly SolidColorBrush WarningText = Make("#9A4F38");

            private static SolidColorBrush Make(string hex)
            {
                SolidColorBrush brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
                brush.Freeze();
                return brush;
            }
        }

        private readonly StateStore _store;
        private readonly AppState _state;
        private readonly ObservableCollection<MaterialRow> _rows;
        private readonly ObservableCollection<MaterialRow> _ignoredRows;
        private readonly Dictionary<string, object> _normalThemeResources = new Dictionary<string, object>();
        private List<MaterialFileEntry> _files;
        private MaterialFileEntry _currentFile;
        private ParsedMaterialList _parsed;
        private string _folder;
        private EmptyKind _emptyKind;
        private bool _saveFailed;
        private bool _showIgnored;
        private bool _scrollMainToTop;
        private MaterialRow _selectedRow;

        private Button _pinButton;
        private System.Windows.Shapes.Path _pinIconPath;
        private RotateTransform _pinIconRotation;
        private Button _refreshButton;
        private Button _minimizeButton;
        private Button _closeButton;
        private Grid _shell;
        private Grid _hitTestUnderlay;
        private Canvas _animationLayer;
        private Border _windowFrameOuter;
        private Border _windowFrameInner;
        private Border _navBar;
        private Button _mainTabButton;
        private Button _ignoreTabButton;
        private TextBlock _mainTabTitle;
        private TextBlock _ignoreTabTitle;
        private Border _mainTabBadge;
        private Border _ignoreTabBadge;
        private TextBlock _mainTabBadgeText;
        private TextBlock _ignoreTabBadgeText;
        private Grid _contextRow;
        private TextBlock _folderGlyphText;
        private TextBlock _folderNameText;
        private TextBlock _folderChevronText;
        private Button _folderButton;
        private Button _fileButton;
        private TextBlock _fileGlyphText;
        private TextBlock _fileNameText;
        private TextBlock _chevronText;
        private Grid _progressPanel;
        private TextBlock _progressSummary;
        private TextBlock _percentText;
        private ProgressBar _progressBar;
        private Grid _ignoreSummaryPanel;
        private TextBlock _ignoreSummary;
        private Border _columnHeader;
        private Grid _columnHeaderGrid;
        private TextBlock _headerNameText;
        private TextBlock _headerTotalText;
        private TextBlock _headerStackText;
        private Grid _listHost;
        private ScrollViewer _rowsScroll;
        private ItemsControl _rowsList;
        private ScrollViewer _ignoredScroll;
        private ItemsControl _ignoredList;
        private StackPanel _emptyState;
        private Border _emptyIconBadge;
        private TextBlock _emptyGlyph;
        private TextBlock _emptyTitle;
        private TextBlock _emptyDesc;
        private Button _emptyButton;
        private TextBlock _hintText;
        private Button _resetButton;
        private Button _settingsButton;
        private Button _textureButton;
        private TextBlock _textureLabelText;
        private Button _transparentButton;
        private TextBlock _transparentLabelText;
        private Grid _settingsOverlay;
        private Button _settingsBackButton;
        private Button _hotkeyCaptureButton;
        private TextBlock _hotkeyHintText;
        private Border _hotkeyKeyBadge;
        private TextBlock _hotkeyKeyText;
        private Button _restoreHotkeyButton;
        private TextBlock _hotkeyStatusText;
        private Button[] _listShortcutButtons;
        private Border[] _listShortcutBadges;
        private TextBlock[] _listShortcutKeyTexts;
        private Button _restoreListShortcutsButton;
        private int _listShortcutCaptureIndex = -1;
        private Grid _confirmOverlay;
        private Button _confirmResetButton;
        private Button _confirmCancelButton;
        private Button _settingsMinimizeButton;
        private Button _settingsCloseButton;
        private Popup _filePopup;

        private enum EmptyKind
        {
            None,
            NoFolder,
            NoTxt,
            ScanError,
            ParseError,
            MainEmpty,
            IgnoreEmpty
        }

        public MainWindow()
        {
            Resources = LoadUiResources();
            CaptureThemeResources();
            _store = new StateStore();
            _state = _store.Load();
            _rows = new ObservableCollection<MaterialRow>();
            _ignoredRows = new ObservableCollection<MaterialRow>();
            _files = new List<MaterialFileEntry>();

            InitializeWindow();
            BuildInterface();
            _textureErrorNotifier = delegate(string message)
            {
                try
                {
                    TextureErrorDialog dialog = new TextureErrorDialog(this, message);
                    dialog.ShowDialog();
                }
                catch
                {
                    MessageBox.Show(this, message, "贴图加载出错", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            };
            UpdateTextureUi();
            UpdateTransparentUi();
            ApplyPinState();
            LoadInitialState();
        }

        internal static ResourceDictionary LoadUiResources()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("MaterialScreen.UI.xaml"))
            {
                if (stream == null)
                {
                    throw new InvalidOperationException("找不到界面资源 MaterialScreen.UI.xaml。");
                }

                using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                {
                    return (ResourceDictionary)XamlReader.Parse(reader.ReadToEnd());
                }
            }
        }

        private void InitializeWindow()
        {
            Title = "材料小屏";
            Width = DefaultWindowWidth;
            Height = DefaultWindowHeight;
            MinWidth = MinimumWindowWidth;
            MinHeight = MinimumWindowHeight;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            ResizeMode = ResizeMode.CanResize;
            Background = Brushes.Transparent;
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 0,
                CornerRadius = new CornerRadius(0),
                GlassFrameThickness = new Thickness(0),
                ResizeBorderThickness = new Thickness(6),
                UseAeroCaptionButtons = false
            });
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            RestoreWindowPlacement();
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            FontFamily = UiFont;
            FontSize = 13;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            try
            {
                string exePath = Assembly.GetExecutingAssembly().Location;
                using (System.Drawing.Icon icon = System.Drawing.Icon.ExtractAssociatedIcon(exePath))
                {
                    if (icon != null)
                    {
                        Icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
                            icon.Handle,
                            Int32Rect.Empty,
                            BitmapSizeOptions.FromEmptyOptions());
                    }
                }
            }
            catch
            {
                // The window still works if Windows cannot extract the associated icon.
            }

            PreviewKeyDown += OnWindowPreviewKeyDown;
            PreviewMouseDown += OnWindowPreviewMouseDown;
            Deactivated += OnWindowDeactivated;
            LocationChanged += delegate(object sender, EventArgs e)
            {
                CaptureWindowPlacement();
            };
            SizeChanged += delegate(object sender, SizeChangedEventArgs e)
            {
                CaptureWindowPlacement();
            };
        }

        private Style StyleOf(string key)
        {
            return (Style)FindResource(key);
        }

        private static TextBlock MakeText(string text, double size, Brush color, FontWeight weight, FontFamily family)
        {
            TextBlock block = new TextBlock
            {
                Text = text,
                FontSize = size,
                FontWeight = weight,
                VerticalAlignment = VerticalAlignment.Center
            };
            SetThemedForeground(block, TextBlock.ForegroundProperty, color);
            if (family != null)
            {
                block.FontFamily = family;
            }

            return block;
        }

        private static TextBlock MakeGlyph(string code, double size, Brush color)
        {
            TextBlock block = new TextBlock
            {
                Text = code,
                FontFamily = IconFont,
                FontSize = size,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            SetThemedForeground(block, TextBlock.ForegroundProperty, color);
            return block;
        }

        private static string ThemeTextResourceKey(Brush color)
        {
            if (ReferenceEquals(color, Palette.Ink)) return "UiTextInkBrush";
            if (ReferenceEquals(color, Palette.InkSoft)) return "UiTextInkSoftBrush";
            if (ReferenceEquals(color, Palette.Muted)) return "UiTextMutedBrush";
            if (ReferenceEquals(color, Palette.Faint)) return "UiTextFaintBrush";
            if (ReferenceEquals(color, Palette.Accent)) return "UiTextAccentBrush";
            if (ReferenceEquals(color, Palette.IgnoredText)) return "UiTextIgnoredBrush";
            if (ReferenceEquals(color, Palette.Error)) return "UiTextErrorBrush";
            if (ReferenceEquals(color, Palette.WarningText)) return "UiTextWarningBrush";
            return null;
        }

        private static void SetThemedForeground(DependencyObject target, DependencyProperty property, Brush color)
        {
            string key = ThemeTextResourceKey(color);
            if (key == null)
            {
                target.SetValue(property, color);
                return;
            }

            FrameworkElement element = target as FrameworkElement;
            if (element != null)
            {
                element.SetResourceReference(property, key);
                return;
            }

            FrameworkContentElement content = target as FrameworkContentElement;
            if (content != null)
            {
                content.SetResourceReference(property, key);
            }
        }

        private void BuildInterface()
        {
            _shell = new Grid();
            _shell.SetResourceReference(Panel.BackgroundProperty, "UiCanvasBrush");
            Grid main = new Grid { Margin = new Thickness(24, 18, 24, 12) };

            // Windows sends clicks through fully transparent pixels of a layered window.
            // This underlay is visually transparent but has alpha 1/255 in 透明化 mode, so
            // the whole window stays clickable, including the middle of outline-only controls.
            _hitTestUnderlay = new Grid();
            _hitTestUnderlay.SetResourceReference(Panel.BackgroundProperty, "UiHitTestUnderlayBrush");
            Panel.SetZIndex(_hitTestUnderlay, -10);
            _shell.Children.Add(_hitTestUnderlay);

            _animationLayer = new Canvas
            {
                IsHitTestVisible = false,
                ClipToBounds = true
            };
            Panel.SetZIndex(_animationLayer, 12);
            _shell.Children.Add(_animationLayer);

            for (int i = 0; i < 7; i++)
            {
                main.RowDefinitions.Add(new RowDefinition
                {
                    Height = i == 5 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto
                });
            }

            _shell.Children.Add(main);
            main.Children.Add(BuildHeader());
            main.Children.Add(BuildContextRow());
            main.Children.Add(BuildNavigation());
            main.Children.Add(BuildSummaryHost());
            main.Children.Add(BuildColumnHeader());
            main.Children.Add(BuildListHost());
            main.Children.Add(BuildFooter());

            for (int i = 0; i < main.Children.Count; i++)
            {
                Grid.SetRow(main.Children[i], i);
            }

            _settingsOverlay = BuildSettingsOverlay();
            _settingsOverlay.Visibility = Visibility.Collapsed;
            Panel.SetZIndex(_settingsOverlay, 15);
            _shell.Children.Add(_settingsOverlay);

            _confirmOverlay = BuildConfirmOverlay();
            Panel.SetZIndex(_confirmOverlay, 20);
            _shell.Children.Add(_confirmOverlay);

            _windowFrameOuter = new Border
            {
                BorderThickness = new Thickness(2),
                IsHitTestVisible = false,
                SnapsToDevicePixels = true
            };
            _windowFrameOuter.SetResourceReference(Border.BorderBrushProperty, "UiWindowFrameOuterBrush");
            Panel.SetZIndex(_windowFrameOuter, 30);
            _shell.Children.Add(_windowFrameOuter);

            _windowFrameInner = new Border
            {
                BorderThickness = new Thickness(1),
                Margin = new Thickness(2),
                IsHitTestVisible = false,
                SnapsToDevicePixels = true
            };
            _windowFrameInner.SetResourceReference(Border.BorderBrushProperty, "UiWindowFrameInnerBrush");
            Panel.SetZIndex(_windowFrameInner, 31);
            _shell.Children.Add(_windowFrameInner);
            Content = _shell;
        }

        private Rectangle PrepareRowGhost(MaterialRow row, ItemsControl list)
        {
            if (!IsVisible || _animationLayer == null || list == null || row == null)
            {
                return null;
            }

            FrameworkElement container =
                list.ItemContainerGenerator.ContainerFromItem(row) as FrameworkElement;
            if (container == null || container.ActualWidth <= 0 || container.ActualHeight <= 0)
            {
                return null;
            }

            try
            {
                Point origin = container.TranslatePoint(new Point(0, 0), _animationLayer);
                VisualBrush brush = new VisualBrush(container)
                {
                    Stretch = Stretch.Fill
                };
                Rectangle ghost = new Rectangle
                {
                    Width = container.ActualWidth,
                    Height = container.ActualHeight,
                    Fill = brush,
                    IsHitTestVisible = false,
                    RenderTransform = new TranslateTransform(0, 0)
                };
                Canvas.SetLeft(ghost, origin.X);
                Canvas.SetTop(ghost, origin.Y);
                _animationLayer.Children.Add(ghost);
                return ghost;
            }
            catch
            {
                // The flying row is only a short visual flourish; the action itself must never fail.
                return null;
            }
        }

        private void DiscardRowGhost(Rectangle ghost)
        {
            if (ghost == null)
            {
                return;
            }

            if (_animationLayer != null)
            {
                _animationLayer.Children.Remove(ghost);
            }

            VisualBrush brush = ghost.Fill as VisualBrush;
            if (brush != null)
            {
                brush.Visual = null;
            }
        }

        private void RunRowGhostAnimation(Rectangle ghost, bool toRight)
        {
            if (ghost == null)
            {
                return;
            }

            TranslateTransform slide = ghost.RenderTransform as TranslateTransform;
            if (slide == null)
            {
                DiscardRowGhost(ghost);
                return;
            }

            double offsetX = toRight ? 32.0 : -32.0;
            const double offsetY = -24.0;
            TimeSpan duration = TimeSpan.FromMilliseconds(450);
            DoubleAnimation fade = new DoubleAnimation(1.0, 0.0, duration)
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };
            CubicEase slideEase = new CubicEase { EasingMode = EasingMode.EaseOut };
            DoubleAnimation moveX = new DoubleAnimation(0.0, offsetX, duration)
            {
                EasingFunction = slideEase
            };
            DoubleAnimation moveY = new DoubleAnimation(0.0, offsetY, duration)
            {
                EasingFunction = slideEase
            };
            fade.Completed += delegate
            {
                DiscardRowGhost(ghost);
            };
            ghost.BeginAnimation(UIElement.OpacityProperty, fade);
            slide.BeginAnimation(TranslateTransform.XProperty, moveX);
            slide.BeginAnimation(TranslateTransform.YProperty, moveY);
        }

        private Grid BuildHeader()
        {
            Grid header = new Grid
            {
                Height = 42,
                Margin = new Thickness(0, 0, 0, 2)
            };
            header.Background = Brushes.Transparent;
            header.MouseLeftButtonDown += OnTitleBarMouseLeftButtonDown;
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Grid mark = new Grid { Width = 38, Height = 38 };
            Border markBack = new Border
            {
                CornerRadius = new CornerRadius(12)
            };
            markBack.SetResourceReference(Border.BackgroundProperty, "UiLogoBackBrush");
            mark.Children.Add(markBack);
            Canvas art = new Canvas { Width = 38, Height = 38 };
            art.Children.Add(MakeBar(8, 12, 13, 3, "UiLogoBarBrush", 1.0));
            art.Children.Add(MakeBar(8, 18, 10, 3, "UiLogoBarBrush", 0.66));
            art.Children.Add(MakeBar(8, 24, 7, 3, "UiLogoBarBrush", 0.40));
            Border checkBadge = new Border
            {
                Width = 14,
                Height = 14,
                CornerRadius = new CornerRadius(7)
            };
            checkBadge.SetResourceReference(Border.BackgroundProperty, "UiLogoCircleBrush");
            art.Children.Add(checkBadge);
            Canvas.SetLeft(checkBadge, 18);
            Canvas.SetTop(checkBadge, 18);
            System.Windows.Shapes.Path tick = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 2.2,6.2 L 5,9 L 10.2,3.4"),
                StrokeThickness = 1.8,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            };
            tick.SetResourceReference(Shape.StrokeProperty, "UiLogoBarBrush");
            Canvas.SetLeft(tick, 20.9);
            Canvas.SetTop(tick, 21.9);
            art.Children.Add(tick);
            mark.Children.Add(art);
            Grid.SetColumn(mark, 0);
            header.Children.Add(mark);

            StackPanel titleStack = new StackPanel
            {
                Margin = new Thickness(11, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            titleStack.Children.Add(MakeText("材料小屏", 19.5, Palette.Ink, FontWeights.Bold, UiFont));
            TextBlock subtitle = MakeText("LITEMATICA  ·  材料队列", 9.3, Palette.Faint, FontWeights.SemiBold, UiFont);
            subtitle.Margin = new Thickness(1, 2, 0, 0);
            titleStack.Children.Add(subtitle);
            Grid.SetColumn(titleStack, 1);
            header.Children.Add(titleStack);

            // Upright thumbtack drawn as vector art: cap at the top, needle pointing down.
            // In the pinned state it rotates clockwise 90 degrees, so the needle points left.
            Geometry pinGeometry = Geometry.Parse(
                "M 4.8,2.2 H 11.2 A 1.2,1.2 0 0 1 12.4,3.4 V 4.0 H 3.6 V 3.4 A 1.2,1.2 0 0 1 4.8,2.2 Z " +
                "M 5.2,4.0 H 10.8 L 10.1,8.0 H 5.9 Z " +
                "M 3.2,8.0 H 12.8 A 0.9,0.9 0 0 1 13.7,8.9 V 9.1 A 0.9,0.9 0 0 1 12.8,10.0 H 3.2 " +
                "A 0.9,0.9 0 0 1 2.3,9.1 V 8.9 A 0.9,0.9 0 0 1 3.2,8.0 Z " +
                "M 7.35,10.0 H 8.65 V 14.2 L 8.0,15.35 L 7.35,14.2 Z");
            _pinIconRotation = new RotateTransform(0);
            _pinIconPath = new System.Windows.Shapes.Path
            {
                Data = pinGeometry,
                Width = 16,
                Height = 16,
                Stretch = Stretch.Uniform,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = _pinIconRotation,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _pinButton = new Button
            {
                Style = StyleOf("PinButtonStyle"),
                Content = _pinIconPath,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _pinButton.Click += OnPinClick;
            AutomationProperties.SetName(_pinButton, "将窗口固定在最前");

            _refreshButton = new Button
            {
                Style = StyleOf("IconButtonStyle"),
                Content = MakeGlyph(GlyphRefresh, 14.5, Palette.InkSoft),
                ToolTip = "更新并排序：重新读取当前材料清单，按需求总数从高到低排列材料清单和忽略列表，已勾选项留在末尾",
                VerticalAlignment = VerticalAlignment.Center
            };
            _refreshButton.Click += OnRefreshClick;
            AutomationProperties.SetName(_refreshButton, "更新并按需求总数排序");

            _minimizeButton = new Button
            {
                Style = StyleOf("IconButtonStyle"),
                Content = MakeGlyph(GlyphMinimize, 12.5, Palette.InkSoft),
                ToolTip = "最小化窗口",
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _minimizeButton.Click += OnMinimizeClick;
            AutomationProperties.SetName(_minimizeButton, "最小化窗口");

            _closeButton = new Button
            {
                Style = StyleOf("IconButtonStyle"),
                Content = MakeGlyph(GlyphClose, 12.5, Palette.InkSoft),
                ToolTip = "关闭窗口",
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _closeButton.Click += OnCloseClick;
            AutomationProperties.SetName(_closeButton, "关闭窗口");

            StackPanel headerActions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            headerActions.Children.Add(_pinButton);
            headerActions.Children.Add(_refreshButton);
            headerActions.Children.Add(_minimizeButton);
            headerActions.Children.Add(_closeButton);
            Grid.SetColumn(headerActions, 2);
            header.Children.Add(headerActions);
            return header;
        }

        private static Border MakeBar(
            double left, double top, double width, double height, string backgroundResourceKey, double opacity)
        {
            Border bar = new Border
            {
                Width = width,
                Height = height,
                CornerRadius = new CornerRadius(height / 2.0),
                Opacity = opacity
            };
            bar.SetResourceReference(Border.BackgroundProperty, backgroundResourceKey);
            Canvas.SetLeft(bar, left);
            Canvas.SetTop(bar, top);
            return bar;
        }

        private Border BuildNavigation()
        {
            _navBar = new Border
            {
                Height = 38,
                Margin = new Thickness(0, 8, 0, 0),
                Padding = new Thickness(3),
                CornerRadius = new CornerRadius(12),
                SnapsToDevicePixels = true
            };
            _navBar.SetResourceReference(Border.BackgroundProperty, "UiNavTrackBrush");
            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _mainTabButton = new Button
            {
                Style = StyleOf("NavTabButtonStyle"),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            _mainTabButton.Click += OnMainTabClick;
            AutomationProperties.SetName(_mainTabButton, "材料清单菜单");
            _mainTabTitle = MakeText("材料清单", 11.8, Palette.Ink, FontWeights.SemiBold, UiFont);
            _mainTabBadge = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(6, 0, 0, 0),
                MinWidth = 20,
                VerticalAlignment = VerticalAlignment.Center
            };
            _mainTabBadgeText = MakeText("0", 10.2, Palette.Accent, FontWeights.SemiBold, NumberFont);
            _mainTabBadgeText.HorizontalAlignment = HorizontalAlignment.Center;
            _mainTabBadge.Child = _mainTabBadgeText;
            StackPanel mainContent = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            mainContent.Children.Add(_mainTabTitle);
            mainContent.Children.Add(_mainTabBadge);
            _mainTabButton.Content = mainContent;
            Grid.SetColumn(_mainTabButton, 0);
            grid.Children.Add(_mainTabButton);

            _ignoreTabButton = new Button
            {
                Style = StyleOf("NavTabButtonStyle"),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            _ignoreTabButton.Click += OnIgnoreTabClick;
            AutomationProperties.SetName(_ignoreTabButton, "忽略列表菜单");
            _ignoreTabTitle = MakeText("忽略列表", 11.8, Palette.Muted, FontWeights.SemiBold, UiFont);
            _ignoreTabBadge = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(6, 0, 0, 0),
                MinWidth = 20,
                VerticalAlignment = VerticalAlignment.Center
            };
            _ignoreTabBadgeText = MakeText("0", 10.2, Palette.IgnoredText, FontWeights.SemiBold, NumberFont);
            _ignoreTabBadgeText.HorizontalAlignment = HorizontalAlignment.Center;
            _ignoreTabBadge.Child = _ignoreTabBadgeText;
            StackPanel ignoreContent = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            ignoreContent.Children.Add(_ignoreTabTitle);
            ignoreContent.Children.Add(_ignoreTabBadge);
            _ignoreTabButton.Content = ignoreContent;
            Grid.SetColumn(_ignoreTabButton, 1);
            grid.Children.Add(_ignoreTabButton);

            _navBar.Child = grid;
            return _navBar;
        }

        private Grid BuildContextRow()
        {
            _contextRow = new Grid
            {
                Height = 38,
                Margin = new Thickness(0, 12, 0, 0)
            };
            _contextRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34, GridUnitType.Star) });
            _contextRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66, GridUnitType.Star) });

            // Compact folder chooser: folder icon, current folder name, chevron.
            _folderButton = new Button
            {
                Style = StyleOf("SelectorButtonStyle"),
                Height = 38,
                Padding = new Thickness(9, 0, 9, 0),
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "选择材料列表所在文件夹"
            };
            _folderButton.Click += OnChooseFolderClick;
            AutomationProperties.SetName(_folderButton, "选择材料列表所在文件夹");

            Grid folderContent = new Grid();
            folderContent.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            folderContent.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            folderContent.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _folderGlyphText = MakeGlyph(GlyphFolder, 13.5, Palette.Accent);
            _folderGlyphText.Margin = new Thickness(0, 0, 6, 0);
            _folderGlyphText.HorizontalAlignment = HorizontalAlignment.Left;
            Grid.SetColumn(_folderGlyphText, 0);
            folderContent.Children.Add(_folderGlyphText);

            _folderNameText = MakeText("选择文件夹", 11.8, Palette.Ink, FontWeights.SemiBold, UiFont);
            _folderNameText.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid.SetColumn(_folderNameText, 1);
            folderContent.Children.Add(_folderNameText);

            _folderChevronText = MakeGlyph(GlyphChevronDown, 8.8, Palette.Muted);
            _folderChevronText.Margin = new Thickness(6, 0, 0, 0);
            Grid.SetColumn(_folderChevronText, 2);
            folderContent.Children.Add(_folderChevronText);
            _folderButton.Content = folderContent;
            Grid.SetColumn(_folderButton, 0);
            _contextRow.Children.Add(_folderButton);

            // Compact current-file chooser on the same line.
            _fileButton = new Button
            {
                Style = StyleOf("SelectorButtonStyle"),
                Height = 38,
                Padding = new Thickness(9, 0, 9, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "展开这个文件夹里的 TXT / CSV 材料清单"
            };
            _fileButton.Click += OnFileButtonClick;
            AutomationProperties.SetName(_fileButton, "选择材料清单");

            Grid content = new Grid();
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _fileGlyphText = MakeGlyph(GlyphFile, 13.5, Palette.Accent);
            _fileGlyphText.Margin = new Thickness(0, 0, 6, 0);
            _fileGlyphText.HorizontalAlignment = HorizontalAlignment.Left;
            Grid.SetColumn(_fileGlyphText, 0);
            content.Children.Add(_fileGlyphText);

            _fileNameText = MakeText(string.Empty, 11.8, Palette.Ink, FontWeights.SemiBold, UiFont);
            _fileNameText.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid.SetColumn(_fileNameText, 1);
            content.Children.Add(_fileNameText);

            _chevronText = MakeGlyph(GlyphChevronDown, 8.8, Palette.Muted);
            _chevronText.Margin = new Thickness(6, 0, 0, 0);
            Grid.SetColumn(_chevronText, 2);
            content.Children.Add(_chevronText);

            _fileButton.Content = content;
            Grid.SetColumn(_fileButton, 1);
            _contextRow.Children.Add(_fileButton);
            return _contextRow;
        }

        private Grid BuildProgress()
        {
            Grid panel = new Grid { Margin = new Thickness(0, 12, 0, 8) };
            _progressPanel = panel;
            panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Grid labels = new Grid();
            labels.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            labels.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _progressSummary = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(_progressSummary, 0);
            labels.Children.Add(_progressSummary);

            _percentText = MakeText("—", 12, Palette.Accent, FontWeights.SemiBold, NumberFont);
            _percentText.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(_percentText, 1);
            labels.Children.Add(_percentText);
            Grid.SetRow(labels, 0);
            panel.Children.Add(labels);

            _progressBar = new ProgressBar
            {
                Style = StyleOf("FlatProgressBarStyle"),
                Minimum = 0,
                Maximum = 1,
                Value = 0,
                Margin = new Thickness(0, 6, 0, 0)
            };
            Grid.SetRow(_progressBar, 1);
            panel.Children.Add(_progressBar);
            return panel;
        }

        private Grid BuildSummaryHost()
        {
            Grid host = new Grid();
            host.Children.Add(BuildProgress());
            _ignoreSummaryPanel = BuildIgnoreSummary();
            _ignoreSummaryPanel.Visibility = Visibility.Collapsed;
            host.Children.Add(_ignoreSummaryPanel);
            return host;
        }

        private Grid BuildIgnoreSummary()
        {
            Grid panel = new Grid { Margin = new Thickness(0, 12, 0, 8) };
            panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _ignoreSummary = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRow(_ignoreSummary, 0);
            panel.Children.Add(_ignoreSummary);
            Border rule = new Border
            {
                Height = 1,
                Margin = new Thickness(0, 9, 0, 0)
            };
            rule.SetResourceReference(Border.BackgroundProperty, "UiBorderBrush");
            Grid.SetRow(rule, 1);
            panel.Children.Add(rule);
            return panel;
        }

        private Border BuildColumnHeader()
        {
            _columnHeader = new Border
            {
                Height = 22,
                Padding = new Thickness(15, 0, 10, 0),
                Margin = new Thickness(0, 0, 8, 6),
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(1)
            };
            _columnHeaderGrid = new Grid();

            _headerNameText = MakeText("物品", 10.5, Palette.Muted, FontWeights.SemiBold, UiFont);
            _headerNameText.HorizontalAlignment = HorizontalAlignment.Left;
            Grid.SetColumn(_headerNameText, 1);
            _columnHeaderGrid.Children.Add(_headerNameText);

            _headerTotalText = MakeText("需求总数", 10.5, Palette.Muted, FontWeights.SemiBold, UiFont);
            _headerTotalText.HorizontalAlignment = HorizontalAlignment.Right;
            _headerTotalText.Margin = new Thickness(0, 0, 2, 0);
            Grid.SetColumn(_headerTotalText, 2);
            _columnHeaderGrid.Children.Add(_headerTotalText);

            _headerStackText = MakeText("组数", 10.5, Palette.Muted, FontWeights.SemiBold, UiFont);
            _headerStackText.HorizontalAlignment = HorizontalAlignment.Right;
            _headerStackText.Margin = new Thickness(0, 0, 12, 0);
            _headerStackText.ToolTip = "按 64 个/组换算：满组数 x64 + 余数";
            Grid.SetColumn(_headerStackText, 3);
            _columnHeaderGrid.Children.Add(_headerStackText);

            ConfigureColumnHeader(false, false);
            _columnHeader.Child = _columnHeaderGrid;
            return _columnHeader;
        }

        private void ConfigureColumnHeader(bool ignoredView, bool showTextures)
        {
            if (_columnHeaderGrid == null)
            {
                return;
            }

            // The icon/text/value columns must match the row template. The trailing action
            // columns differ between the two lists, so they are rebuilt when switching views.
            _columnHeaderGrid.ColumnDefinitions.Clear();
            int offset = showTextures ? 1 : 0;
            if (showTextures)
            {
                _columnHeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
            }

            _columnHeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _columnHeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
            _columnHeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            if (ignoredView)
            {
                _columnHeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });
                _columnHeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            }
            else
            {
                _columnHeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });
                _columnHeaderGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            }

            Grid.SetColumn(_headerNameText, offset);
            Grid.SetColumn(_headerTotalText, offset + 1);
            Grid.SetColumn(_headerStackText, offset + 2);
        }

        private Grid BuildListHost()
        {
            _listHost = new Grid();
            _rowsScroll = new ScrollViewer
            {
                // Keep the 8px scrollbar gutter reserved even for short lists so rows and
                // the sticky header always share exactly the same content width.
                VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                PanningMode = PanningMode.VerticalOnly,
                Focusable = false
            };

            Style scrollBarBase = StyleOf("ThinScrollBarStyle");
            _rowsScroll.Resources.Add(typeof(ScrollBar), new Style(typeof(ScrollBar), scrollBarBase));

            _rowsList = new ItemsControl
            {
                ItemsSource = _rows,
                ItemTemplate = (DataTemplate)FindResource("MaterialRowTemplateNoIcons"),
                Focusable = false
            };
            _rowsList.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(OnMainRowButtonClick));
            _rowsList.AddHandler(Mouse.PreviewMouseDownEvent,
                new MouseButtonEventHandler(OnMainListPreviewMouseLeftButtonDown));
            _rowsScroll.Content = _rowsList;
            _listHost.Children.Add(_rowsScroll);

            _ignoredScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                PanningMode = PanningMode.VerticalOnly,
                Focusable = false,
                Visibility = Visibility.Collapsed
            };
            _ignoredScroll.Resources.Add(typeof(ScrollBar), new Style(typeof(ScrollBar), scrollBarBase));
            _ignoredList = new ItemsControl
            {
                ItemsSource = _ignoredRows,
                ItemTemplate = (DataTemplate)FindResource("IgnoredRowTemplateNoIcons"),
                Focusable = false
            };
            _ignoredList.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(OnIgnoredRowButtonClick));
            _ignoredList.AddHandler(Mouse.PreviewMouseDownEvent,
                new MouseButtonEventHandler(OnIgnoredListPreviewMouseLeftButtonDown));
            _ignoredScroll.Content = _ignoredList;
            _listHost.Children.Add(_ignoredScroll);

            _emptyState = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 12, 10),
                Visibility = Visibility.Collapsed
            };

            _emptyIconBadge = new Border
            {
                Width = 64,
                Height = 64,
                CornerRadius = new CornerRadius(22),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _emptyIconBadge.SetResourceReference(Border.BackgroundProperty, "UiAccentSoftBrush");
            _emptyGlyph = MakeGlyph(GlyphEmptyFolder, 26, Palette.Accent);
            _emptyIconBadge.Child = _emptyGlyph;
            _emptyState.Children.Add(_emptyIconBadge);

            _emptyTitle = MakeText(string.Empty, 15.5, Palette.Ink, FontWeights.SemiBold, UiFont);
            _emptyTitle.HorizontalAlignment = HorizontalAlignment.Center;
            _emptyTitle.Margin = new Thickness(0, 15, 0, 0);
            _emptyState.Children.Add(_emptyTitle);

            _emptyDesc = MakeText(string.Empty, 12, Palette.Muted, FontWeights.Normal, UiFont);
            _emptyDesc.HorizontalAlignment = HorizontalAlignment.Center;
            _emptyDesc.TextAlignment = TextAlignment.Center;
            _emptyDesc.TextWrapping = TextWrapping.Wrap;
            _emptyDesc.LineHeight = 20;
            _emptyDesc.MaxWidth = 330;
            _emptyDesc.Margin = new Thickness(0, 6, 0, 0);
            _emptyState.Children.Add(_emptyDesc);

            _emptyButton = new Button
            {
                Style = StyleOf("PrimaryButtonStyle"),
                Content = "选择文件夹",
                Padding = new Thickness(20, 10, 20, 10),
                Margin = new Thickness(0, 17, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _emptyButton.Click += OnEmptyActionClick;
            _emptyState.Children.Add(_emptyButton);

            _listHost.Children.Add(_emptyState);
            return _listHost;
        }

        private Grid BuildFooter()
        {
            Grid footer = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _settingsButton = new Button
            {
                Style = StyleOf("LinkButtonStyle"),
                Width = 26,
                Height = 26,
                Padding = new Thickness(0),
                Margin = new Thickness(0, 0, 4, 0),
                Content = MakeGlyph(GlyphSettings, 14.5, Palette.InkSoft),
                ToolTip = "设置",
                VerticalAlignment = VerticalAlignment.Center
            };
            _settingsButton.Click += OnSettingsClick;
            AutomationProperties.SetName(_settingsButton, "打开设置");

            _textureLabelText = MakeText("显示贴图", 10.8, Palette.InkSoft, FontWeights.SemiBold, UiFont);
            _textureButton = new Button
            {
                Style = StyleOf("LinkButtonStyle"),
                Height = 26,
                MinWidth = 58,
                Padding = new Thickness(8, 0, 8, 0),
                Content = _textureLabelText,
                ToolTip = "显示物品贴图（从本机 Minecraft 读取）",
                VerticalAlignment = VerticalAlignment.Center
            };
            _textureButton.Click += OnTextureToggleClick;
            AutomationProperties.SetName(_textureButton, "显示物品贴图");

            _transparentLabelText = MakeText("透明化", 10.8, Palette.InkSoft, FontWeights.SemiBold, UiFont);
            _transparentButton = new Button
            {
                Style = StyleOf("LinkButtonStyle"),
                Height = 26,
                MinWidth = 50,
                Padding = new Thickness(8, 0, 8, 0),
                Margin = new Thickness(4, 0, 0, 0),
                Content = _transparentLabelText,
                ToolTip = "透明化（方便对照游戏画面）",
                VerticalAlignment = VerticalAlignment.Center
            };
            _transparentButton.Click += OnTransparentToggleClick;
            AutomationProperties.SetName(_transparentButton, "透明化窗口");

            StackPanel leftTools = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 5, 0)
            };
            leftTools.Children.Add(_settingsButton);
            leftTools.Children.Add(_textureButton);
            leftTools.Children.Add(_transparentButton);
            Grid.SetColumn(leftTools, 0);
            footer.Children.Add(leftTools);

            _hintText = MakeText(string.Empty, 10.8, Palette.WarningText, FontWeights.Normal, UiFont);
            _hintText.TextWrapping = TextWrapping.Wrap;
            _hintText.LineHeight = 17;
            _hintText.Margin = new Thickness(0, 0, 8, 0);
            _hintText.VerticalAlignment = VerticalAlignment.Center;
            _hintText.Visibility = Visibility.Collapsed;
            Grid.SetColumn(_hintText, 1);
            footer.Children.Add(_hintText);

            _resetButton = new Button
            {
                Style = StyleOf("LinkButtonStyle"),
                Content = "重置队列",
                ToolTip = "清除所有勾选和忽略项，并恢复材料表原始顺序",
                VerticalAlignment = VerticalAlignment.Center
            };
            _resetButton.Click += OnResetClick;
            Grid.SetColumn(_resetButton, 2);
            footer.Children.Add(_resetButton);
            return footer;
        }

        private Grid BuildSettingsOverlay()
        {
            Grid overlay = new Grid
            {
                Visibility = Visibility.Collapsed
            };
            overlay.SetResourceReference(Panel.BackgroundProperty, "UiCanvasBrush");
            Grid page = new Grid { Margin = new Thickness(24, 18, 24, 16) };
            for (int i = 0; i < 7; i++)
            {
                page.RowDefinitions.Add(new RowDefinition
                {
                    Height = i == 6 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto
                });
            }

            Grid header = new Grid { Height = 42 };
            header.Background = Brushes.Transparent;
            header.MouseLeftButtonDown += OnTitleBarMouseLeftButtonDown;
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _settingsBackButton = new Button
            {
                Style = StyleOf("IconButtonStyle"),
                Content = MakeGlyph(GlyphBack, 14, Palette.InkSoft),
                ToolTip = "返回材料小屏",
                VerticalAlignment = VerticalAlignment.Center
            };
            _settingsBackButton.Click += OnSettingsBackClick;
            AutomationProperties.SetName(_settingsBackButton, "返回材料小屏");
            Grid.SetColumn(_settingsBackButton, 0);
            header.Children.Add(_settingsBackButton);

            StackPanel titleStack = new StackPanel
            {
                Margin = new Thickness(11, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            titleStack.Children.Add(MakeText("设置", 19.5, Palette.Ink, FontWeights.Bold, UiFont));
            TextBlock subtitle = MakeText("快捷键", 9.3, Palette.Faint, FontWeights.SemiBold, UiFont);
            subtitle.Margin = new Thickness(1, 2, 0, 0);
            titleStack.Children.Add(subtitle);
            Grid.SetColumn(titleStack, 1);
            header.Children.Add(titleStack);

            _settingsMinimizeButton = new Button
            {
                Style = StyleOf("IconButtonStyle"),
                Content = MakeGlyph(GlyphMinimize, 12.5, Palette.InkSoft),
                ToolTip = "最小化窗口",
                VerticalAlignment = VerticalAlignment.Center
            };
            _settingsMinimizeButton.Click += OnMinimizeClick;
            AutomationProperties.SetName(_settingsMinimizeButton, "最小化窗口");

            _settingsCloseButton = new Button
            {
                Style = StyleOf("IconButtonStyle"),
                Content = MakeGlyph(GlyphClose, 12.5, Palette.InkSoft),
                ToolTip = "关闭窗口",
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _settingsCloseButton.Click += OnCloseClick;
            AutomationProperties.SetName(_settingsCloseButton, "关闭窗口");

            StackPanel settingsActions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            settingsActions.Children.Add(_settingsMinimizeButton);
            settingsActions.Children.Add(_settingsCloseButton);
            Grid.SetColumn(settingsActions, 2);
            header.Children.Add(settingsActions);
            Grid.SetRow(header, 0);
            page.Children.Add(header);

            TextBlock section = MakeText("全局快捷键", 11.5, Palette.Muted, FontWeights.SemiBold, UiFont);
            section.Margin = new Thickness(0, 20, 0, 8);
            Grid.SetRow(section, 1);
            page.Children.Add(section);

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _hotkeyCaptureButton = new Button
            {
                Style = StyleOf("SelectorButtonStyle"),
                Height = 64,
                Padding = new Thickness(13, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "点击后按下新快捷键；按下快捷键会显示小屏并固定在所有窗口上方"
            };
            _hotkeyCaptureButton.Click += OnHotkeyCaptureClick;
            AutomationProperties.SetName(_hotkeyCaptureButton, "设置置顶快捷键");

            Grid captureContent = new Grid();
            captureContent.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            captureContent.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            textStack.Children.Add(MakeText("显示并置顶", 13.5, Palette.Ink, FontWeights.SemiBold, UiFont));
            _hotkeyHintText = MakeText("点击这里，然后按下新的快捷键", 10.5, Palette.Muted, FontWeights.Normal, UiFont);
            _hotkeyHintText.Margin = new Thickness(0, 3, 0, 0);
            textStack.Children.Add(_hotkeyHintText);
            Grid.SetColumn(textStack, 0);
            captureContent.Children.Add(textStack);

            _hotkeyKeyBadge = new Border
            {
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(10, 0, 0, 0),
                MinWidth = 54,
                VerticalAlignment = VerticalAlignment.Center,
                BorderThickness = new Thickness(1)
            };
            _hotkeyKeyBadge.SetResourceReference(Border.BackgroundProperty, "UiNavTrackBrush");
            _hotkeyKeyBadge.SetResourceReference(Border.BorderBrushProperty, "UiBorderBrush");
            _hotkeyKeyText = MakeText("`", 13, Palette.Ink, FontWeights.SemiBold,
                new FontFamily("Bahnschrift, Microsoft YaHei UI"));
            _hotkeyKeyText.HorizontalAlignment = HorizontalAlignment.Center;
            _hotkeyKeyBadge.Child = _hotkeyKeyText;
            Grid.SetColumn(_hotkeyKeyBadge, 1);
            captureContent.Children.Add(_hotkeyKeyBadge);
            _hotkeyCaptureButton.Content = captureContent;
            Grid.SetColumn(_hotkeyCaptureButton, 0);
            row.Children.Add(_hotkeyCaptureButton);

            _restoreHotkeyButton = new Button
            {
                Style = StyleOf("SecondaryButtonStyle"),
                Content = "恢复默认",
                MinWidth = 72,
                Height = 36,
                Padding = new Thickness(12, 0, 12, 0),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "恢复默认快捷键 `"
            };
            _restoreHotkeyButton.Click += OnRestoreDefaultHotkeyClick;
            AutomationProperties.SetName(_restoreHotkeyButton, "恢复默认置顶快捷键");
            Grid.SetColumn(_restoreHotkeyButton, 1);
            row.Children.Add(_restoreHotkeyButton);
            Grid.SetRow(row, 2);
            page.Children.Add(row);

            Grid listSectionHeader = new Grid { Margin = new Thickness(0, 18, 0, 8) };
            listSectionHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            listSectionHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBlock listSection = MakeText("列表操作快捷键", 11.5, Palette.Muted, FontWeights.SemiBold, UiFont);
            Grid.SetColumn(listSection, 0);
            listSectionHeader.Children.Add(listSection);

            _restoreListShortcutsButton = new Button
            {
                Style = StyleOf("LinkButtonStyle"),
                Content = "恢复默认",
                Padding = new Thickness(8, 3, 8, 3),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "把列表操作快捷键恢复为 ↑ ↓ → ←"
            };
            _restoreListShortcutsButton.Click += OnRestoreDefaultListShortcutsClick;
            AutomationProperties.SetName(_restoreListShortcutsButton, "恢复默认列表操作快捷键");
            Grid.SetColumn(_restoreListShortcutsButton, 1);
            listSectionHeader.Children.Add(_restoreListShortcutsButton);
            Grid.SetRow(listSectionHeader, 3);
            page.Children.Add(listSectionHeader);

            _listShortcutButtons = new Button[ListShortcutCount];
            _listShortcutBadges = new Border[ListShortcutCount];
            _listShortcutKeyTexts = new TextBlock[ListShortcutCount];
            StackPanel listShortcutRows = new StackPanel();
            for (int i = 0; i < ListShortcutCount; i++)
            {
                int shortcutIndex = i;
                Button shortcutButton = new Button
                {
                    Style = StyleOf("SelectorButtonStyle"),
                    Height = 48,
                    Padding = new Thickness(13, 0, 12, 0),
                    Margin = new Thickness(0, 0, 0, 6),
                    Tag = shortcutIndex,
                    ToolTip = ListShortcutToolTip(shortcutIndex)
                };
                shortcutButton.Click += OnListShortcutRowClick;
                AutomationProperties.SetName(shortcutButton, "设置" + ListShortcutTitle(shortcutIndex) + "快捷键");

                Grid shortcutContent = new Grid();
                shortcutContent.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                shortcutContent.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                TextBlock titleText = MakeText(ListShortcutTitle(shortcutIndex), 12.5, Palette.Ink, FontWeights.SemiBold, UiFont);
                Grid.SetColumn(titleText, 0);
                shortcutContent.Children.Add(titleText);

                Border badge = new Border
                {
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(10, 4, 10, 4),
                    Margin = new Thickness(10, 0, 0, 0),
                    MinWidth = 52,
                    VerticalAlignment = VerticalAlignment.Center,
                    BorderThickness = new Thickness(1)
                };
                badge.SetResourceReference(Border.BackgroundProperty, "UiNavTrackBrush");
                badge.SetResourceReference(Border.BorderBrushProperty, "UiBorderBrush");
                TextBlock keyText = MakeText(string.Empty, 12.5, Palette.Ink, FontWeights.SemiBold,
                    new FontFamily("Bahnschrift, Microsoft YaHei UI"));
                keyText.HorizontalAlignment = HorizontalAlignment.Center;
                badge.Child = keyText;
                Grid.SetColumn(badge, 1);
                shortcutContent.Children.Add(badge);
                shortcutButton.Content = shortcutContent;

                _listShortcutButtons[i] = shortcutButton;
                _listShortcutBadges[i] = badge;
                _listShortcutKeyTexts[i] = keyText;
                listShortcutRows.Children.Add(shortcutButton);
            }

            Grid.SetRow(listShortcutRows, 4);
            page.Children.Add(listShortcutRows);

            _hotkeyStatusText = MakeText("按 Esc 可以返回主界面。", 11, Palette.Muted, FontWeights.Normal, UiFont);
            _hotkeyStatusText.TextWrapping = TextWrapping.Wrap;
            _hotkeyStatusText.LineHeight = 18;
            _hotkeyStatusText.Margin = new Thickness(0, 10, 0, 0);
            _hotkeyStatusText.HorizontalAlignment = HorizontalAlignment.Left;
            Grid.SetRow(_hotkeyStatusText, 5);
            page.Children.Add(_hotkeyStatusText);

            UpdateListShortcutUi();

            overlay.Children.Add(page);
            return overlay;
        }

        private Grid BuildConfirmOverlay()
        {
            Grid overlay = new Grid
            {
                Visibility = Visibility.Collapsed
            };
            overlay.SetResourceReference(Panel.BackgroundProperty, "UiScrimBrush");
            overlay.MouseLeftButtonDown += OnConfirmOverlayMouseDown;
            overlay.SizeChanged += delegate(object sender, SizeChangedEventArgs e)
            {
                double width = Math.Min(330, Math.Max(280, e.NewSize.Width - 48));
                overlay.Tag = width;
                if (overlay.Children.Count > 0 && overlay.Children[0] is Grid)
                {
                    ((Grid)overlay.Children[0]).Width = width + 20;
                }
            };

            Grid cardHost = new Grid
            {
                Width = 350,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(16, 0, 16, 0)
            };
            Border shadow = new Border
            {
                CornerRadius = new CornerRadius(18),
                Margin = new Thickness(0),
                Effect = new DropShadowEffect
                {
                    BlurRadius = 32,
                    ShadowDepth = 8,
                    Direction = 270,
                    Opacity = 0.25,
                    Color = (Color)ColorConverter.ConvertFromString("#1B2A23")
                }
            };
            shadow.SetResourceReference(Border.BackgroundProperty, "UiSurfaceBrush");
            cardHost.Children.Add(shadow);

            Border card = new Border
            {
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(22, 20, 22, 18)
            };
            card.SetResourceReference(Border.BackgroundProperty, "UiSurfaceBrush");
            card.SetResourceReference(Border.BorderBrushProperty, "UiBorderBrush");
            StackPanel stack = new StackPanel();
            stack.Children.Add(MakeText("重置这份清单？", 16.5, Palette.Ink, FontWeights.Bold, UiFont));
            TextBlock desc = MakeText("会清除所有勾选和忽略项，并恢复材料表里的原始顺序。", 12, Palette.Muted, FontWeights.Normal, UiFont);
            desc.TextWrapping = TextWrapping.Wrap;
            desc.LineHeight = 20;
            desc.Margin = new Thickness(0, 8, 0, 0);
            stack.Children.Add(desc);

            StackPanel buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 18, 0, 0)
            };
            _confirmCancelButton = new Button
            {
                Style = StyleOf("SecondaryButtonStyle"),
                Content = "取消",
                MinWidth = 74,
                Margin = new Thickness(0, 0, 8, 0)
            };
            _confirmCancelButton.Click += OnConfirmCancelClick;
            buttons.Children.Add(_confirmCancelButton);

            _confirmResetButton = new Button
            {
                Style = StyleOf("PrimaryButtonStyle"),
                Content = "重置",
                MinWidth = 78
            };
            _confirmResetButton.Click += OnConfirmResetClick;
            buttons.Children.Add(_confirmResetButton);
            stack.Children.Add(buttons);

            card.Child = stack;
            cardHost.Children.Add(card);
            overlay.Children.Add(cardHost);
            return overlay;
        }
    }
}
