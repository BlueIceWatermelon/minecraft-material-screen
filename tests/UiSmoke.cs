using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using MaterialScreen;

internal static class UiSmoke
{
    private static int _passed;
    private static int _failed;

    private static void Check(bool condition, string name)
    {
        if (condition)
        {
            _passed++;
            Console.WriteLine("PASS  " + name);
        }
        else
        {
            _failed++;
            Console.WriteLine("FAIL  " + name);
        }
    }

    private static T Field<T>(object target, string name)
    {
        FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null)
        {
            throw new InvalidOperationException("Field not found: " + name);
        }

        return (T)field.GetValue(target);
    }

    private static object Invoke(object target, string methodName, params object[] arguments)
    {
        MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
        if (method == null)
        {
            throw new InvalidOperationException("Method not found: " + methodName);
        }

        return method.Invoke(target, arguments);
    }

    private static void SetField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null)
        {
            throw new InvalidOperationException("Field not found: " + name);
        }

        field.SetValue(target, value);
    }

    private static byte BrushAlpha(Brush brush)
    {
        SolidColorBrush solid = brush as SolidColorBrush;
        return solid == null ? (byte)0 : solid.Color.A;
    }

    private static bool IsWhiteOpaque(Brush brush)
    {
        SolidColorBrush solid = brush as SolidColorBrush;
        return solid != null && solid.Color.A == 255 &&
               solid.Color.R == 255 && solid.Color.G == 255 && solid.Color.B == 255;
    }

    private static int CountOccurrences(string text, string value)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(value))
        {
            return 0;
        }

        int count = 0;
        int index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }

    private static bool PressListShortcut(Window window, Key key, ModifierKeys modifiers, bool isRepeat)
    {
        object result = Invoke(window, "HandleListShortcutInput", key, modifiers, isRepeat);
        return result is bool && (bool)result;
    }

    private static void ClickRowBody(DependencyObject source)
    {
        MouseButtonEventArgs args = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left);
        args.RoutedEvent = Mouse.PreviewMouseDownEvent;
        args.Source = source;
        ((UIElement)source).RaiseEvent(args);
        FlushDispatcher();
    }

    private static T FindAncestor<T>(DependencyObject source) where T : DependencyObject
    {
        DependencyObject current = source;
        while (current != null && !(current is T))
        {
            current = VisualTreeHelper.GetParent(current);
        }

        return current as T;
    }

    private static byte PixelAlphaAt(FrameworkElement element, int x, int y)
    {
        RenderTargetBitmap bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(element.ActualWidth), (int)Math.Ceiling(element.ActualHeight),
            96, 96, PixelFormats.Pbgra32);
        bitmap.Render(element);
        byte[] pixel = new byte[4];
        bitmap.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
        return pixel[3];
    }

    private static string Names(IEnumerable<MaterialRow> rows)
    {
        return string.Join(",", rows.Select(x => x.Name + (x.IsChecked ? "*" : "")).ToArray());
    }

    private static bool IsMainSorted(IEnumerable<MaterialRow> rows)
    {
        bool seenChecked = false;
        long? lastUnchecked = null;
        long? lastChecked = null;
        foreach (MaterialRow row in rows)
        {
            if (row.IsChecked)
            {
                seenChecked = true;
                if (lastChecked.HasValue && lastChecked.Value < row.Total)
                {
                    return false;
                }

                lastChecked = row.Total;
            }
            else
            {
                if (seenChecked || (lastUnchecked.HasValue && lastUnchecked.Value < row.Total))
                {
                    return false;
                }

                lastUnchecked = row.Total;
            }
        }

        return true;
    }

    private static T FindDescendant<T>(DependencyObject parent) where T : DependencyObject
    {
        if (parent == null)
        {
            return null;
        }

        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            T match = child as T;
            if (match != null)
            {
                return match;
            }

            T deeper = FindDescendant<T>(child);
            if (deeper != null)
            {
                return deeper;
            }
        }

        return null;
    }

    private static List<T> FindDescendants<T>(DependencyObject parent) where T : DependencyObject
    {
        List<T> results = new List<T>();
        if (parent == null)
        {
            return results;
        }

        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            T match = child as T;
            if (match != null)
            {
                results.Add(match);
            }

            results.AddRange(FindDescendants<T>(child));
        }

        return results;
    }

    private static void FlushDispatcher()
    {
        DispatcherFrame frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(delegate
        {
            frame.Continue = false;
        }));
        Dispatcher.PushFrame(frame);
    }

    private static void Render(Window window, string path, double width, double height)
    {
        FrameworkElement root = (FrameworkElement)window.Content;
        root.InvalidateMeasure();
        root.InvalidateArrange();
        root.Measure(new Size(width, height));
        root.Arrange(new Rect(0, 0, width, height));
        root.UpdateLayout();
        FlushDispatcher();
        root.UpdateLayout();
        FlushDispatcher();

        RenderTargetBitmap bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(width), (int)Math.Ceiling(height), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(root);
        PngBitmapEncoder encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using (FileStream stream = File.Create(path))
        {
            encoder.Save(stream);
        }
    }

    private static void ClickButton(Window window, Button button)
    {
        if (button == null)
        {
            throw new InvalidOperationException("Expected button was not generated by the row template.");
        }

        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
        FlushDispatcher();
        ((FrameworkElement)window.Content).UpdateLayout();
        FlushDispatcher();
    }

    private static void RenderElement(FrameworkElement element, string path, Brush background)
    {
        DrawingVisual visual = new DrawingVisual();
        using (DrawingContext context = visual.RenderOpen())
        {
            context.DrawRectangle(background, null, new Rect(0, 0, element.ActualWidth, element.ActualHeight));
            context.DrawRectangle(new VisualBrush(element), null, new Rect(0, 0, element.ActualWidth, element.ActualHeight));
        }

        RenderTargetBitmap bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(element.ActualWidth), (int)Math.Ceiling(element.ActualHeight),
            96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        PngBitmapEncoder encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using (FileStream stream = File.Create(path))
        {
            encoder.Save(stream);
        }
    }

    private static void RenderOnDemoBackground(Window window, string path, double width, double height)
    {
        FrameworkElement root = (FrameworkElement)window.Content;
        root.InvalidateMeasure();
        root.InvalidateArrange();
        root.Measure(new Size(width, height));
        root.Arrange(new Rect(0, 0, width, height));
        root.UpdateLayout();
        FlushDispatcher();
        root.UpdateLayout();
        FlushDispatcher();

        DrawingVisual visual = new DrawingVisual();
        using (DrawingContext context = visual.RenderOpen())
        {
            LinearGradientBrush sky = new LinearGradientBrush(
                Color.FromRgb(113, 167, 222), Color.FromRgb(201, 227, 241), 90);
            context.DrawRectangle(sky, null, new Rect(0, 0, width, height));
            context.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 231, 170)), null,
                new Point(width - 104, 86), 38, 38);

            SolidColorBrush cloud = new SolidColorBrush(Color.FromArgb(170, 255, 255, 255));
            context.DrawRoundedRectangle(cloud, null, new Rect(48, 82, 94, 18), 9, 9);
            context.DrawRoundedRectangle(cloud, null, new Rect(80, 64, 74, 18), 9, 9);
            context.DrawRoundedRectangle(cloud, null, new Rect(275, 132, 116, 20), 10, 10);
            context.DrawRoundedRectangle(cloud, null, new Rect(314, 114, 62, 20), 10, 10);
            context.DrawRoundedRectangle(cloud, null, new Rect(362, 244, 86, 16), 8, 8);

            // Blocky hills and ground stand in for a gameplay screen so the README can
            // show what the transparent app looks like without shipping game assets.
            context.DrawRectangle(new SolidColorBrush(Color.FromRgb(134, 173, 170)), null,
                new Rect(0, 332, 152, 60));
            context.DrawRectangle(new SolidColorBrush(Color.FromRgb(116, 157, 157)), null,
                new Rect(112, 308, 150, 84));
            context.DrawRectangle(new SolidColorBrush(Color.FromRgb(137, 176, 172)), null,
                new Rect(234, 342, 126, 50));
            context.DrawRectangle(new SolidColorBrush(Color.FromRgb(120, 162, 162)), null,
                new Rect(330, 316, 164, 76));

            const double tile = 48;
            const double groundTop = 360;
            for (int row = 0; row * tile < height - groundTop; row++)
            {
                for (int col = 0; col * tile < width; col++)
                {
                    int variant = (row * 7 + col * 11) % 3;
                    Color fill;
                    if (row == 0)
                    {
                        fill = Color.FromRgb((byte)(134 + variant * 7), (byte)(169 + variant * 4),
                            (byte)(109 + variant * 5));
                    }
                    else
                    {
                        fill = Color.FromRgb((byte)(165 + variant * 5), (byte)(132 + variant * 4),
                            (byte)(99 + variant * 3));
                    }

                    Rect block = new Rect(col * tile, groundTop + row * tile, tile, tile);
                    context.DrawRectangle(new SolidColorBrush(fill),
                        new Pen(new SolidColorBrush(Color.FromArgb(35, 40, 45, 30)), 1), block);
                    context.DrawRectangle(new SolidColorBrush(Color.FromArgb(32, 255, 255, 255)), null,
                        new Rect(block.X + 4, block.Y + 4, 10, 5));
                    context.DrawRectangle(new SolidColorBrush(Color.FromArgb(28, 30, 40, 30)), null,
                        new Rect(block.Right - 13, block.Bottom - 10, 8, 5));
                }
            }

            context.DrawRectangle(new VisualBrush(root), null, new Rect(0, 0, width, height));
        }

        RenderTargetBitmap bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(width), (int)Math.Ceiling(height), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        PngBitmapEncoder encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using (FileStream stream = File.Create(path))
        {
            encoder.Save(stream);
        }
    }

    private static Button FindRowButton(ItemsControl list, MaterialRow row, string tag)
    {
        list.UpdateLayout();
        FlushDispatcher();
        DependencyObject container = (DependencyObject)list.ItemContainerGenerator.ContainerFromItem(row);
        List<Button> buttons = FindDescendants<Button>(container);
        Button button = buttons.FirstOrDefault(x => object.Equals(x.Tag, tag));
        if (button == null)
        {
            throw new InvalidOperationException("Row button not found: " + tag);
        }

        return button;
    }

    private static void ClickMainRowButton(Window window, MaterialRow row, string tag)
    {
        ItemsControl list = Field<ItemsControl>(window, "_rowsList");
        Button button = FindRowButton(list, row, tag);
        ClickButton(window, button);
    }

    private static void ClickIgnoredRowButton(Window window, MaterialRow row, string tag)
    {
        ItemsControl list = Field<ItemsControl>(window, "_ignoredList");
        Button button = FindRowButton(list, row, tag);
        ClickButton(window, button);
    }

    private static void ClickRow(Window window, MaterialRow row)
    {
        ClickMainRowButton(window, row, "toggle");
    }

    private static int CheckedCount(Window window)
    {
        ObservableCollection<MaterialRow> rows = Field<ObservableCollection<MaterialRow>>(window, "_rows");
        return rows.Count(x => x.IsChecked);
    }

    private static bool HasIconFile(MaterialRow row)
    {
        Uri uri;
        return !string.IsNullOrEmpty(row.IconPath) &&
               Uri.TryCreate(row.IconPath, UriKind.Absolute, out uri) &&
               uri.IsFile && File.Exists(uri.LocalPath);
    }

    private static double RightEdge(TextBlock block, Visual relativeTo)
    {
        Point point = block.TransformToAncestor(relativeTo).Transform(new Point(block.ActualWidth, 0));
        return point.X;
    }

    private static string MakeCopyOfSample(string source, string directory, string name, DateTime modifiedUtc)
    {
        string path = Path.Combine(directory, name);
        File.Copy(source, path, true);
        File.SetLastWriteTimeUtc(path, modifiedUtc);
        return path;
    }

    [STAThread]
    private static int Main(string[] args)
    {
        string root = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\.."));
        string outputDirectory = args.Length > 0 ? Path.GetFullPath(args[0]) : Path.Combine(root, "build\\qa");
        Directory.CreateDirectory(outputDirectory);

        string scratch = Path.Combine(Path.GetTempPath(), "MaterialScreen-ui-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        Environment.SetEnvironmentVariable("MATERIAL_SCREEN_DATA_DIR", Path.Combine(scratch, "state"));
        string publicDemoRoot = null;

        try
        {
            string fixture = Path.Combine(root, "tests\\fixtures\\material_list_sample.txt");
            Application app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            MainWindow window = new MainWindow();
            const double clientWidth = 494;
            const double clientHeight = 774;
            Grid shell = Field<Grid>(window, "_shell");
            Grid hitTestUnderlay = Field<Grid>(window, "_hitTestUnderlay");
            Canvas animationLayer = Field<Canvas>(window, "_animationLayer");
            Border frameOuter = Field<Border>(window, "_windowFrameOuter");
            Border frameInner = Field<Border>(window, "_windowFrameInner");
            Button minimizeButton = Field<Button>(window, "_minimizeButton");
            Button closeButton = Field<Button>(window, "_closeButton");
            WindowChrome chrome = WindowChrome.GetWindowChrome(window);
            Check(window.WindowStyle == WindowStyle.None && window.AllowsTransparency &&
                  window.Opacity == 1.0 && BrushAlpha(window.Background) == 0 &&
                  chrome != null && chrome.ResizeBorderThickness.Left > 0 &&
                  minimizeButton != null && closeButton != null &&
                  AutomationProperties.GetName(minimizeButton) == "最小化窗口" &&
                  AutomationProperties.GetName(closeButton) == "关闭窗口",
                "ui: the layered frame is borderless and provides custom minimize and close buttons");
            Check(BrushAlpha(shell.Background) == 255,
                "ui: normal mode paints an opaque warm canvas inside the transparent window frame");
            Check(hitTestUnderlay != null && hitTestUnderlay.IsHitTestVisible &&
                  Panel.GetZIndex(hitTestUnderlay) < 0 &&
                  BrushAlpha(hitTestUnderlay.Background) == 0,
                "ui: normal mode keeps a non-painted hit-test underlay behind the content");
            Check(animationLayer != null && !animationLayer.IsHitTestVisible && animationLayer.ClipToBounds,
                "ui: the check animation uses a clipped, non-interactive transient layer");
            Grid confirmOverlayField = Field<Grid>(window, "_confirmOverlay");
            Check(frameOuter != null && frameInner != null &&
                  !frameOuter.IsHitTestVisible && !frameInner.IsHitTestVisible &&
                  Panel.GetZIndex(frameOuter) > Panel.GetZIndex(confirmOverlayField) &&
                  Panel.GetZIndex(frameInner) > Panel.GetZIndex(confirmOverlayField) &&
                  BrushAlpha(frameOuter.BorderBrush) == 255 && BrushAlpha(frameInner.BorderBrush) == 0,
                "ui: a non-interactive outer frame sits above the overlays and keeps a subtle normal-mode outline");

            // 1. A fresh install has no hard-coded folder and invites the user to choose one.
            ObservableCollection<MaterialRow> rows = Field<ObservableCollection<MaterialRow>>(window, "_rows");
            ObservableCollection<MaterialRow> ignoredRows =
                Field<ObservableCollection<MaterialRow>>(window, "_ignoredRows");
            TextBlock fileName = Field<TextBlock>(window, "_fileNameText");
            Button fileButton = Field<Button>(window, "_fileButton");
            TextBlock folderName = Field<TextBlock>(window, "_folderNameText");
            Button mainTab = Field<Button>(window, "_mainTabButton");
            Button ignoreTab = Field<Button>(window, "_ignoreTabButton");
            TextBlock mainBadge = Field<TextBlock>(window, "_mainTabBadgeText");
            TextBlock ignoreBadge = Field<TextBlock>(window, "_ignoreTabBadgeText");
            TextBlock progress = Field<TextBlock>(window, "_progressSummary");
            ScrollViewer rowsScroll = Field<ScrollViewer>(window, "_rowsScroll");
            ScrollViewer ignoredScroll = Field<ScrollViewer>(window, "_ignoredScroll");
            Grid progressPanel = Field<Grid>(window, "_progressPanel");
            Grid ignoreSummaryPanel = Field<Grid>(window, "_ignoreSummaryPanel");
            Border columnHeader = Field<Border>(window, "_columnHeader");
            StackPanel emptyState = Field<StackPanel>(window, "_emptyState");
            TextBlock hint = Field<TextBlock>(window, "_hintText");
            Button reset = Field<Button>(window, "_resetButton");

            Render(window, Path.Combine(outputDirectory, "ui-nofolder.png"), clientWidth, clientHeight);
            Check(rows.Count == 0 && ignoredRows.Count == 0, "ui: fresh install starts with no hard-coded folder");
            Check(fileName.Text == "请先选择文件夹" && !Field<Button>(window, "_fileButton").IsEnabled &&
                  !Field<Button>(window, "_refreshButton").IsEnabled && !reset.IsEnabled,
                "ui: first launch disables file controls until a folder is chosen");
            Check(Field<TextBlock>(window, "_emptyTitle").Text == "选一个材料文件夹" && !ignoreTab.IsEnabled,
                "ui: first launch shows the choose-folder empty state");

            Grid contextRow = Field<Grid>(window, "_contextRow");
            Button folderButton = Field<Button>(window, "_folderButton");
            Border navBar = Field<Border>(window, "_navBar");
            List<Button> contextButtons = FindDescendants<Button>(contextRow);
            Check(contextButtons.Contains(folderButton) && contextButtons.Contains(Field<Button>(window, "_fileButton")) &&
                  contextButtons.Count == 2,
                "ui: folder chooser and current-file chooser share one compact row");
            Point folderAt = folderButton.TranslatePoint(new Point(0, 0), contextRow);
            Point fileAt = Field<Button>(window, "_fileButton").TranslatePoint(new Point(0, 0), contextRow);
            Check(folderButton.ActualHeight <= 38.1 && Field<Button>(window, "_fileButton").ActualHeight <= 38.1 &&
                  Math.Abs(folderAt.Y - fileAt.Y) < 0.5 && fileAt.X > folderAt.X,
                "ui: compact folder and file selectors are aligned side by side and reduced in height");
            Check(Grid.GetRow(contextRow) < Grid.GetRow(navBar),
                "ui: material-list and ignore-list menu sits below the folder/file row");

            // Use a neutral public-documents demo folder for screenshots, so published
            // images do not expose a local user name or game directory.
            publicDemoRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments),
                "MaterialScreenDemo");
            if (Directory.Exists(publicDemoRoot))
            {
                publicDemoRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments),
                    "MaterialScreenDemo-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            }

            string publicDemoFolder = Path.Combine(publicDemoRoot, "litematica");
            Directory.CreateDirectory(publicDemoFolder);
            File.Copy(fixture, Path.Combine(publicDemoFolder, "material_list_2026-12-27_00.00.57.txt"), true);
            Invoke(window, "OpenFolder", publicDemoFolder, null);
            FlushDispatcher();
            Render(window, Path.Combine(outputDirectory, "ui-main.png"), clientWidth, clientHeight);

            Check(rows.Count == 29, "ui: first-run opens the sample and renders 29 rows");
            Check(ignoredRows.Count == 0, "ui: first-run ignore queue is empty");
            Check(fileName.Text == "示例投影" && object.Equals(fileButton.ToolTip, "material_list_2026-12-27_00.00.57.txt"),
                "ui: selector shows projection title and only reveals TXT filename in its tooltip");
            Check(folderName.Text == "litematica", "ui: folder card shows selected folder name");
            Check(CheckedCount(window) == 0, "ui: first-run rows are unchecked");
            Check(object.Equals(mainTab.Tag, "active") && ignoreTab.IsEnabled && !object.Equals(ignoreTab.Tag, "active"),
                "ui: menu bar starts on material list and enables ignore list");
            Check(mainBadge.Text == "29" && ignoreBadge.Text == "0", "ui: menu badges show main and ignored counts");
            ItemsControl rowsList = Field<ItemsControl>(window, "_rowsList");
            DependencyObject firstContainer = (DependencyObject)rowsList.ItemContainerGenerator.ContainerFromItem(rows[0]);
            List<Button> firstRowButtons = FindDescendants<Button>(firstContainer);
            Check(firstRowButtons.Any(x => object.Equals(x.Tag, "ignore")) &&
                  firstRowButtons.Any(x => object.Equals(x.Tag, "toggle")) &&
                  firstRowButtons.Count == 2,
                "ui: each material row generates one ignore button and one circle button");
            FrameworkElement windowRoot = (FrameworkElement)window.Content;
            Button settingsButton = Field<Button>(window, "_settingsButton");
            Button textureButton = Field<Button>(window, "_textureButton");
            TextBlock textureLabel = Field<TextBlock>(window, "_textureLabelText");
            Button transparentButton = Field<Button>(window, "_transparentButton");
            TextBlock transparentLabel = Field<TextBlock>(window, "_transparentLabelText");
            Point gearAt = settingsButton.TranslatePoint(new Point(0, 0), windowRoot);
            Point textureButtonAt = textureButton.TranslatePoint(new Point(0, 0), windowRoot);
            Point transparentButtonAt = transparentButton.TranslatePoint(new Point(0, 0), windowRoot);
            Check(Math.Abs(textureButtonAt.Y - gearAt.Y) < 0.5 && textureButtonAt.X > gearAt.X,
                "ui: texture button sits directly to the right of the settings gear");
            Check(Math.Abs(transparentButtonAt.Y - textureButtonAt.Y) < 0.5 &&
                  transparentButtonAt.X > textureButtonAt.X,
                "ui: transparent button sits directly to the right of the texture button");
            Check(window.Opacity == 1.0 && transparentButton.Tag == null &&
                  ((SolidColorBrush)transparentButton.Background).Color.A == 0 &&
                  transparentLabel.Text == "透明化",
                "ui: window starts fully opaque with an inactive 透明化 button");
            Check(!Field<bool>(window, "_showTextures") && textureButton.Tag == null &&
                  ((SolidColorBrush)textureButton.Background).Color.A == 0 &&
                  textureLabel.Text == "显示贴图" &&
                  rows.All(row => string.IsNullOrEmpty(row.IconPath)) &&
                  FindDescendant<Image>(firstContainer) == null,
                "ui: textures are off by default, the text button is not green and no icon files are requested");
            TextBlock headerTotal = Field<TextBlock>(window, "_headerTotalText");
            TextBlock headerStack = Field<TextBlock>(window, "_headerStackText");
            TextBlock mainTotalText = FindDescendants<TextBlock>(firstContainer).First(x => x.Text == "1575");
            TextBlock mainStackText = FindDescendants<TextBlock>(firstContainer).First(x => x.Text == "24x64+39");
            Check(Math.Abs(RightEdge(headerTotal, windowRoot) - RightEdge(mainTotalText, windowRoot)) < 0.51,
                "ui: requirement total header aligns with rows before textures are enabled");
            Check(Math.Abs(RightEdge(headerStack, windowRoot) - RightEdge(mainStackText, windowRoot)) < 0.51,
                "ui: stack header aligns with rows before textures are enabled");

            ClickButton(window, textureButton);
            Check(Field<bool>(window, "_showTextures") && object.Equals(textureButton.Tag, "active") &&
                  ((SolidColorBrush)textureButton.Background).Color.A > 0 &&
                  textureButton.ToolTip.ToString().IndexOf("隐藏", StringComparison.Ordinal) >= 0,
                "ui: clicking the text button turns it green and enables textures");
            Check(rows.All(HasIconFile), "ui: every material row receives an icon file after textures are enabled");
            firstContainer = (DependencyObject)rowsList.ItemContainerGenerator.ContainerFromItem(rows[0]);
            Image firstRowIcon = FindDescendant<Image>(firstContainer);
            Check(firstRowIcon != null && firstRowIcon.ActualWidth >= 24 && firstRowIcon.IsHitTestVisible == false,
                "ui: material texture is rendered before the item name when enabled");
            Render(window, Path.Combine(outputDirectory, "ui-textures.png"), clientWidth, clientHeight);
            TextBlock texturedTotalText = FindDescendants<TextBlock>(firstContainer).First(x => x.Text == "1575");
            TextBlock texturedStackText = FindDescendants<TextBlock>(firstContainer).First(x => x.Text == "24x64+39");
            Check(Math.Abs(RightEdge(headerTotal, windowRoot) - RightEdge(texturedTotalText, windowRoot)) < 0.51 &&
                  Math.Abs(RightEdge(headerStack, windowRoot) - RightEdge(texturedStackText, windowRoot)) < 0.51,
                "ui: headers stay aligned after texture column is added");

            ClickButton(window, textureButton);
            DependencyObject plainContainer = (DependencyObject)rowsList.ItemContainerGenerator.ContainerFromItem(rows[0]);
            Check(!Field<bool>(window, "_showTextures") && textureButton.Tag == null &&
                  ((SolidColorBrush)textureButton.Background).Color.A == 0 &&
                  FindDescendant<Image>(plainContainer) == null,
                "ui: clicking the text button again hides textures and clears its green state");
            Check(BrushAlpha(shell.Background) == 255 && PixelAlphaAt(windowRoot, 10, 400) == 255,
                "ui: before 透明化 the rendered canvas is fully opaque");
            ClickButton(window, transparentButton);
            firstContainer = (DependencyObject)rowsList.ItemContainerGenerator.ContainerFromItem(rows[0]);
            Border firstCard = FindDescendants<Border>(firstContainer).First();
            TextBlock firstNameText = FindDescendants<TextBlock>(firstContainer).First(x => x.Text == rows[0].Name);
            TextBlock firstStackText = FindDescendants<TextBlock>(firstContainer).First(x => x.Text == "24x64+39");
            Border firstStackBadge = FindAncestor<Border>(firstStackText);
            Check(Field<bool>(window, "_isTransparent") && window.Opacity == 1.0 &&
                  object.Equals(transparentButton.Tag, "active") &&
                  BrushAlpha(transparentButton.Background) > 0 &&
                  BrushAlpha(transparentButton.BorderBrush) > 0 &&
                  IsWhiteOpaque(transparentLabel.Foreground) &&
                  transparentButton.ToolTip.ToString().IndexOf("恢复不透明", StringComparison.Ordinal) >= 0,
                "ui: 透明化 keeps its button legible with a dark lifted tile and white label without fading the window");
            Check(BrushAlpha(frameOuter.BorderBrush) == 255 &&
                  ((SolidColorBrush)frameOuter.BorderBrush).Color == Color.FromRgb(0x2F, 0x6B, 0x54) &&
                  BrushAlpha(frameInner.BorderBrush) == 255 &&
                  ((SolidColorBrush)frameInner.BorderBrush).Color == Color.FromRgb(0xFF, 0xF8, 0xEA) &&
                  PixelAlphaAt(windowRoot, 1, 400) == 255 &&
                  PixelAlphaAt(windowRoot, 2, 400) > 0 &&
                  PixelAlphaAt(windowRoot, 10, 400) == 1,
                "ui: 透明化 keeps a visible two-tone outer frame while the interior stays transparent");
            Button pinForTheme = Field<Button>(window, "_pinButton");
            Button updateForTheme = Field<Button>(window, "_refreshButton");
            Button gearForTheme = Field<Button>(window, "_settingsButton");
            Button resetForTheme = Field<Button>(window, "_resetButton");
            Button[] liftedButtons = new Button[]
            {
                pinForTheme, updateForTheme, minimizeButton, closeButton, gearForTheme,
                textureButton, transparentButton, resetForTheme
            };
            Check(liftedButtons.All(x => BrushAlpha(x.Background) > 0 && BrushAlpha(x.BorderBrush) > 0),
                "ui: pin, update, window controls, gear, texture, transparency and reset keep lifted fills");
            Border resetTile = FindDescendant<Border>(resetForTheme);
            Check(!resetForTheme.IsEnabled && resetTile != null &&
                  resetTile.Opacity > 0.55 && resetTile.Opacity < 0.9,
                "ui: a disabled footer action keeps a more legible translucent tile in 透明化 mode");
            Check(BrushAlpha(shell.Background) == 0 &&
                  BrushAlpha(Field<Border>(window, "_navBar").Background) == 0 &&
                  BrushAlpha(Field<ProgressBar>(window, "_progressBar").Background) == 0 &&
                  BrushAlpha(Field<Border>(window, "_emptyIconBadge").Background) == 0 &&
                  BrushAlpha(firstCard.Background) == 0 &&
                  BrushAlpha(firstStackBadge.Background) == 0,
                "ui: 透明化 clears the canvas, navigation, progress track, row and badge fills");
            SolidColorBrush rowOutline = firstCard.BorderBrush as SolidColorBrush;
            Check(rowOutline != null && rowOutline.Color.A > 0 &&
                  rowOutline.Color.R == 255 && rowOutline.Color.G == 255 && rowOutline.Color.B == 255 &&
                  BrushAlpha((Brush)window.FindResource("UiCardCheckedBorderBrush")) > 0 &&
                  BrushAlpha((Brush)window.FindResource("UiIgnoredBorderBrush")) > 0,
                "ui: every material row template keeps a visible white rounded outline in 透明化 mode");
            Check(BrushAlpha(firstNameText.Foreground) == 255 &&
                  BrushAlpha(firstStackText.Foreground) == 255 &&
                  hitTestUnderlay.IsHitTestVisible &&
                  BrushAlpha(hitTestUnderlay.Background) == 1 &&
                  PixelAlphaAt(windowRoot, 10, 400) == 1,
                "ui: 透明化 adds only a 1/255 hit-test veil while the rendered background stays visually transparent");
            List<TextBlock> allTextBlocks = FindDescendants<TextBlock>(windowRoot)
                .Where(x => !string.IsNullOrEmpty(x.Text) && x != progress &&
                            x != Field<TextBlock>(window, "_ignoreSummary")).ToList();
            List<Run> summaryRuns = progress.Inlines.OfType<Run>().ToList();
            Check(allTextBlocks.Count > 30 && allTextBlocks.All(x => IsWhiteOpaque(x.Foreground)) &&
                  summaryRuns.Count > 0 && summaryRuns.All(x => IsWhiteOpaque(x.Foreground)),
                "ui: all generated labels, numbers, icons and button captions turn white in 透明化 mode");

            ClickButton(window, settingsButton);
            Grid transparentSettings = Field<Grid>(window, "_settingsOverlay");
            Check(transparentSettings.Visibility == Visibility.Visible &&
                  BrushAlpha(transparentSettings.Background) == 0 &&
                  BrushAlpha(Field<Border>(window, "_hotkeyKeyBadge").Background) == 0 &&
                  BrushAlpha(Field<Button>(window, "_restoreHotkeyButton").Background) == 0 &&
                  BrushAlpha(Field<Button>(window, "_settingsBackButton").Background) > 0 &&
                  BrushAlpha(Field<Button>(window, "_settingsBackButton").BorderBrush) > 0 &&
                  FindDescendants<TextBlock>(transparentSettings)
                      .Where(x => !string.IsNullOrEmpty(x.Text)).All(x => IsWhiteOpaque(x.Foreground)),
                "ui: the settings page also loses its canvas, shortcut badge and button fills in 透明化 mode");
            ClickButton(window, Field<Button>(window, "_settingsBackButton"));

            Invoke(window, "ShowConfirmReset");
            FlushDispatcher();
            Grid transparentConfirm = Field<Grid>(window, "_confirmOverlay");
            List<Border> confirmBorders = FindDescendants<Border>(transparentConfirm);
            Check(transparentConfirm.Visibility == Visibility.Visible &&
                  BrushAlpha(transparentConfirm.Background) == 0 &&
                  confirmBorders.Count >= 2 &&
                  BrushAlpha(confirmBorders[0].Background) == 0 &&
                  BrushAlpha(confirmBorders[1].Background) == 0 &&
                  BrushAlpha(confirmBorders[1].BorderBrush) == 0 &&
                  FindDescendants<TextBlock>(transparentConfirm)
                      .Where(x => !string.IsNullOrEmpty(x.Text)).All(x => IsWhiteOpaque(x.Foreground)),
                "ui: reset confirmation drops its dim scrim and modal card paints while its text turns white");
            ClickButton(window, Field<Button>(window, "_confirmCancelButton"));

            Popup transparentPopup = (Popup)Invoke(window, "CreateFilePopup");
            Grid transparentPopupRoot = (Grid)transparentPopup.Child;
            transparentPopupRoot.Measure(new Size(transparentPopupRoot.Width, double.PositiveInfinity));
            transparentPopupRoot.Arrange(new Rect(0, 0, transparentPopupRoot.Width, transparentPopupRoot.DesiredSize.Height));
            transparentPopupRoot.UpdateLayout();
            FlushDispatcher();
            List<Border> popupBorders = FindDescendants<Border>(transparentPopupRoot);
            List<Button> popupOptions = FindDescendants<Button>(transparentPopupRoot);
            List<TextBlock> popupTexts = FindDescendants<TextBlock>(transparentPopupRoot)
                .Where(x => !string.IsNullOrEmpty(x.Text)).ToList();
            Check(BrushAlpha(transparentPopupRoot.Background) == 0 &&
                  popupBorders.Count >= 2 &&
                  BrushAlpha(popupBorders[0].Background) == 0 &&
                  BrushAlpha(popupBorders[1].Background) == 0 &&
                  BrushAlpha(popupBorders[1].BorderBrush) == 0 &&
                  popupOptions.Count > 0 &&
                  popupOptions.All(x => BrushAlpha(x.Background) == 0) &&
                  popupTexts.Count > 0 && popupTexts.All(x => IsWhiteOpaque(x.Foreground)),
                "ui: the file dropdown has transparent surfaces and options with white opaque text");

            RenderOnDemoBackground(window, Path.Combine(outputDirectory, "ui-transparent.png"), clientWidth, clientHeight);
            MainWindow reopenedWindow = new MainWindow();
            FlushDispatcher();
            ObservableCollection<MaterialRow> reopenedRows =
                Field<ObservableCollection<MaterialRow>>(reopenedWindow, "_rows");
            Check(reopenedRows.Count == 29 && !Field<bool>(reopenedWindow, "_showTextures") &&
                  Field<Button>(reopenedWindow, "_textureButton").Tag == null &&
                  reopenedRows.All(row => string.IsNullOrEmpty(row.IconPath)),
                "ui: texture visibility is not remembered; a reopened window starts with textures off");
            Check(reopenedWindow.Opacity == 1.0 &&
                  !Field<bool>(reopenedWindow, "_isTransparent") &&
                  Field<Button>(reopenedWindow, "_transparentButton").Tag == null &&
                  BrushAlpha(Field<Grid>(reopenedWindow, "_shell").Background) == 255,
                "ui: 透明化 is not remembered; a fresh window opens with the normal opaque fills");
            string textureWarning = null;
            SetField(reopenedWindow, "_textureErrorNotifier", (Action<string>)delegate(string message)
            {
                textureWarning = message;
            });
            SetField(reopenedWindow, "_textureProvider", MinecraftTextureProvider.CreateForPaths(
                null, null, Path.Combine(scratch, "no-minecraft-textures")));
            ClickButton(reopenedWindow, Field<Button>(reopenedWindow, "_textureButton"));
            FlushDispatcher();
            Check(textureWarning != null &&
                  CountOccurrences(textureWarning, "版本过低") == 1 &&
                  CountOccurrences(textureWarning, "资源格式不兼容") == 1 &&
                  textureWarning.IndexOf("占位图", StringComparison.Ordinal) >= 0,
                "ui: texture loading errors mention the version/resource warning once and mention placeholders");
            TextureErrorDialog errorDialog = new TextureErrorDialog(reopenedWindow, textureWarning);
            FrameworkElement errorRoot = (FrameworkElement)errorDialog.Content;
            List<TextBlock> errorTexts = FindDescendants<TextBlock>(errorRoot)
                .Where(x => !string.IsNullOrEmpty(x.Text)).ToList();
            List<Button> errorButtons = FindDescendants<Button>(errorRoot);
            Check(errorDialog.WindowStyle == WindowStyle.None && !errorDialog.AllowsTransparency &&
                  !errorDialog.ShowInTaskbar && errorDialog.Width >= 420 &&
                  BrushAlpha(errorDialog.Background) == 255 &&
                  BrushAlpha(((Border)errorRoot).Background) == 255 &&
                  errorTexts.Any(x => x.Text == "贴图加载出错") &&
                  errorTexts.Any(x => x.Text.IndexOf("版本过低", StringComparison.Ordinal) >= 0) &&
                  errorButtons.Any(x => object.Equals(x.Content, "知道了")) &&
                  errorButtons.Any(x => AutomationProperties.GetName(x) == "关闭"),
                "ui: texture errors use an opaque warm custom dialog with a single warning and an OK action");
            errorRoot.Measure(new Size(470, double.PositiveInfinity));
            errorRoot.Arrange(new Rect(0, 0, 470, errorRoot.DesiredSize.Height));
            errorRoot.UpdateLayout();
            FlushDispatcher();
            RenderElement(errorRoot, Path.Combine(outputDirectory, "ui-texture-error.png"),
                (Brush)new BrushConverter().ConvertFromString("#F3EFE6"));
            errorDialog.Close();
            ClickButton(window, transparentButton);
            Check(!Field<bool>(window, "_isTransparent") && window.Opacity == 1.0 &&
                  transparentButton.Tag == null &&
                  BrushAlpha(transparentButton.Background) == 0 &&
                  ((SolidColorBrush)transparentLabel.Foreground).Color == Color.FromRgb(0x3A, 0x4A, 0x41) &&
                  BrushAlpha(frameInner.BorderBrush) == 0 &&
                  BrushAlpha(frameOuter.BorderBrush) == 255 &&
                  BrushAlpha(Field<Button>(window, "_pinButton").Background) == 255 &&
                  BrushAlpha(hitTestUnderlay.Background) == 0 &&
                  BrushAlpha(shell.Background) == 255 &&
                  BrushAlpha(Field<Border>(window, "_navBar").Background) == 255 &&
                  BrushAlpha(FindDescendants<Border>(firstContainer).First().Background) == 255,
                "ui: clicking 透明化 again restores every normal background and card fill");
            ClickButton(window, textureButton);

            Button pinButton = Field<Button>(window, "_pinButton");
            Button headerUpdateButton = Field<Button>(window, "_refreshButton");
            System.Windows.Shapes.Path pinIcon = Field<System.Windows.Shapes.Path>(window, "_pinIconPath");
            Check(!window.Topmost && pinButton.Tag == null,
                "ui: new window starts without always-on-top");
            Rect pinBounds = pinIcon.Data.Bounds;
            Check(pinBounds.Height > pinBounds.Width && Math.Abs(pinBounds.Bottom - 15.35) < 0.01,
                "ui: pin icon stands upright, taller than wide, with the needle at the bottom");
            RotateTransform pinRotation = pinIcon.RenderTransform as RotateTransform;
            Check(pinRotation != null && Math.Abs(pinRotation.Angle) < 0.01 &&
                  pinIcon.RenderTransformOrigin.X == 0.5 && pinIcon.RenderTransformOrigin.Y == 0.5,
                "ui: unpinned pin icon is upright and rotates around its centre");
            Point pinAt = pinButton.TranslatePoint(new Point(0, 0), windowRoot);
            Point headerUpdateAt = headerUpdateButton.TranslatePoint(new Point(0, 0), windowRoot);
            Check(Math.Abs(pinAt.Y - headerUpdateAt.Y) < 0.5 && pinAt.X < headerUpdateAt.X &&
                  pinAt.X > windowRoot.ActualWidth / 2.0,
                "ui: pin button sits beside update button in the top-right header");
            Point minimizeAt = minimizeButton.TranslatePoint(new Point(0, 0), windowRoot);
            Point closeAt = closeButton.TranslatePoint(new Point(0, 0), windowRoot);
            Check(Math.Abs(minimizeAt.Y - headerUpdateAt.Y) < 0.5 &&
                  Math.Abs(closeAt.Y - headerUpdateAt.Y) < 0.5 &&
                  minimizeAt.X > headerUpdateAt.X && closeAt.X > minimizeAt.X,
                "ui: minimize and close buttons follow the update button at the top-right");
            ClickButton(window, pinButton);
            Check(window.Topmost && object.Equals(pinButton.Tag, "active") &&
                  Math.Abs(pinRotation.Angle - 90) < 0.01 &&
                  pinButton.ToolTip.ToString().IndexOf("取消固定", StringComparison.Ordinal) >= 0,
                "ui: clicking pin enables always-on-top and lays the icon horizontally with the needle pointing left");
            Render(window, Path.Combine(outputDirectory, "ui-pinned.png"), clientWidth, clientHeight);
            ClickButton(window, pinButton);
            Check(!window.Topmost && pinButton.Tag == null && Math.Abs(pinRotation.Angle) < 0.01 &&
                  pinButton.ToolTip.ToString().IndexOf("固定在最前", StringComparison.Ordinal) >= 0,
                "ui: clicking pin again releases always-on-top and turns the icon upright again");
            Invoke(window, "TogglePinFromHotkey");
            bool hotkeyPinned = window.Topmost && object.Equals(pinButton.Tag, "active") &&
                                Math.Abs(pinRotation.Angle - 90) < 0.01;
            Invoke(window, "TogglePinFromHotkey");
            Check(hotkeyPinned && !window.Topmost && pinButton.Tag == null &&
                  Math.Abs(pinRotation.Angle) < 0.01,
                "ui: first hotkey press shows and pins with the horizontal pin, second press unpins and dismisses");
            ClickButton(window, pinButton);
            MainWindow pinReloadWindow = new MainWindow();
            FlushDispatcher();
            System.Windows.Shapes.Path pinReloadIcon = Field<System.Windows.Shapes.Path>(pinReloadWindow, "_pinIconPath");
            Check(!pinReloadWindow.Topmost && Field<Button>(pinReloadWindow, "_pinButton").Tag == null &&
                  pinReloadIcon.RenderTransform is RotateTransform &&
                  Math.Abs(((RotateTransform)pinReloadIcon.RenderTransform).Angle) < 0.01,
                "ui: always-on-top is not remembered; a fresh window opens unpinned with an upright pin");
            ClickButton(window, pinButton);

            Grid settingsOverlay = Field<Grid>(window, "_settingsOverlay");
            Check(settingsOverlay.Visibility == Visibility.Collapsed &&
                  gearAt.X <= 30 && gearAt.Y > windowRoot.ActualHeight * 0.85,
                "ui: gear button starts at the bottom-left and settings page is hidden");
            ClickButton(window, settingsButton);
            Button settingsMinimizeButton = Field<Button>(window, "_settingsMinimizeButton");
            Button settingsCloseButton = Field<Button>(window, "_settingsCloseButton");
            Check(settingsOverlay.Visibility == Visibility.Visible &&
                  AutomationProperties.GetName(settingsMinimizeButton) == "最小化窗口" &&
                  AutomationProperties.GetName(settingsCloseButton) == "关闭窗口",
                "ui: clicking gear opens the full-page settings overlay with window controls still available");
            TextBlock hotkeyKeyText = Field<TextBlock>(window, "_hotkeyKeyText");
            TextBlock hotkeyStatus = Field<TextBlock>(window, "_hotkeyStatusText");
            Button hotkeyCaptureButton = Field<Button>(window, "_hotkeyCaptureButton");
            Button restoreHotkeyButton = Field<Button>(window, "_restoreHotkeyButton");
            Button settingsBackButton = Field<Button>(window, "_settingsBackButton");
            Check(hotkeyKeyText.Text == "`", "ui: hotkey row shows the default backtick shortcut");
            Render(window, Path.Combine(outputDirectory, "ui-settings.png"), clientWidth, clientHeight);

            ClickButton(window, hotkeyCaptureButton);
            Check(Field<bool>(window, "_hotkeyCapturing") && hotkeyKeyText.Text == "请按键…",
                "ui: clicking the hotkey row enters key-recording mode");
            Render(window, Path.Combine(outputDirectory, "ui-settings-recording.png"), clientWidth, clientHeight);
            Invoke(window, "HandleHotkeyCaptureInput", Key.Escape, ModifierKeys.None);
            FlushDispatcher();
            Check(!Field<bool>(window, "_hotkeyCapturing") && hotkeyKeyText.Text == "`",
                "ui: Esc exits recording without changing the current hotkey");

            ClickButton(window, hotkeyCaptureButton);
            Invoke(window, "HandleHotkeyCaptureInput", Key.M, ModifierKeys.Control);
            FlushDispatcher();
            AppState hotkeyState = Field<AppState>(window, "_state");
            Check(!Field<bool>(window, "_hotkeyCapturing") && hotkeyKeyText.Text == "Ctrl+M" &&
                  hotkeyState.PinHotkeyModifiers == (int)HotkeyConfig.ControlModifier &&
                  hotkeyState.PinHotkeyKey == 0x4D,
                "ui: pressing Ctrl+M saves the combined hotkey and exits recording");
            Check(hotkeyStatus.Text.IndexOf("已保存快捷键：Ctrl+M", StringComparison.Ordinal) >= 0,
                "ui: settings page confirms the saved hotkey");
            Render(window, Path.Combine(outputDirectory, "ui-settings-hotkey.png"), clientWidth, clientHeight);

            ClickButton(window, restoreHotkeyButton);
            Check(hotkeyKeyText.Text == "`" && hotkeyState.PinHotkeyModifiers == 0 &&
                  hotkeyState.PinHotkeyKey == HotkeyConfig.DefaultVirtualKey,
                "ui: restore-default button resets the hotkey to backtick");

            Button[] listShortcutButtons = Field<Button[]>(window, "_listShortcutButtons");
            TextBlock[] listShortcutKeyTexts = Field<TextBlock[]>(window, "_listShortcutKeyTexts");
            Button restoreListShortcutsButton = Field<Button>(window, "_restoreListShortcutsButton");
            Check(listShortcutButtons != null && listShortcutButtons.Length == 4 &&
                  listShortcutKeyTexts != null &&
                  string.Join(",", listShortcutKeyTexts.Select(x => x.Text).ToArray()) == "↑,↓,→,←" &&
                  AutomationProperties.GetName(listShortcutButtons[0]) == "设置选中上一项快捷键" &&
                  AutomationProperties.GetName(listShortcutButtons[3]) == "设置忽略 / 取消忽略快捷键",
                "ui: settings lists four recordable list shortcut rows with arrow defaults");
            ClickButton(window, listShortcutButtons[0]);
            Check(Field<int>(window, "_listShortcutCaptureIndex") == 0 &&
                  listShortcutKeyTexts[0].Text == "请按键…" &&
                  hotkeyStatus.Text.IndexOf("正在设置列表快捷键", StringComparison.Ordinal) >= 0,
                "ui: clicking a list shortcut row starts recording that row");
            Invoke(window, "HandleListShortcutCaptureInput", Key.W, ModifierKeys.Control);
            FlushDispatcher();
            Check(Field<int>(window, "_listShortcutCaptureIndex") == -1 &&
                  listShortcutKeyTexts[0].Text == "Ctrl+W" &&
                  hotkeyState.ListUpModifiers == (int)HotkeyConfig.ControlModifier &&
                  hotkeyState.ListUpKey == 0x57 &&
                  hotkeyStatus.Text.IndexOf("已保存列表快捷键：Ctrl+W", StringComparison.Ordinal) >= 0,
                "ui: recording Ctrl+W saves the custom list shortcut and shows it in the settings row");
            bool customShortcutWorks = PressListShortcut(window, Key.W, ModifierKeys.Control, false);
            Check(customShortcutWorks &&
                  object.ReferenceEquals(Field<MaterialRow>(window, "_selectedRow"), rows[rows.Count - 1]) &&
                  !PressListShortcut(window, Key.Up, ModifierKeys.None, false),
                "ui: a saved custom list shortcut drives navigation while the replaced default no longer applies");
            Invoke(window, "ClearSelectedRow");
            ClickButton(window, listShortcutButtons[1]);
            Invoke(window, "HandleListShortcutCaptureInput", Key.W, ModifierKeys.Control);
            FlushDispatcher();
            Check(Field<int>(window, "_listShortcutCaptureIndex") == 1 &&
                  hotkeyState.ListDownModifiers == 0 &&
                  hotkeyState.ListDownKey == HotkeyConfig.DefaultListDownKey &&
                  hotkeyStatus.Text.IndexOf("已经用于", StringComparison.Ordinal) >= 0 &&
                  hotkeyStatus.Text.IndexOf("选中上一项", StringComparison.Ordinal) >= 0,
                "ui: a duplicate list shortcut is rejected with the action that already uses it");
            Invoke(window, "HandleListShortcutCaptureInput", Key.Escape, ModifierKeys.None);
            FlushDispatcher();
            Check(Field<int>(window, "_listShortcutCaptureIndex") == -1 &&
                  hotkeyStatus.Text.IndexOf("已取消修改", StringComparison.Ordinal) >= 0,
                "ui: Esc cancels list shortcut recording");
            ClickButton(window, restoreListShortcutsButton);
            Check(hotkeyState.ListUpModifiers == 0 && hotkeyState.ListUpKey == HotkeyConfig.DefaultListUpKey &&
                  hotkeyState.ListDownKey == HotkeyConfig.DefaultListDownKey &&
                  hotkeyState.ListCheckKey == HotkeyConfig.DefaultListCheckKey &&
                  hotkeyState.ListIgnoreKey == HotkeyConfig.DefaultListIgnoreKey &&
                  string.Join(",", listShortcutKeyTexts.Select(x => x.Text).ToArray()) == "↑,↓,→,←",
                "ui: restore-default resets all four list shortcuts to arrow keys");
            ClickButton(window, settingsBackButton);
            Check(settingsOverlay.Visibility == Visibility.Collapsed,
                "ui: settings back button returns to the material screen");

            // 1b. Keyboard row selection and actions (Up/Down/Right/Left by default).
            Check(Field<MaterialRow>(window, "_selectedRow") == null,
                "ui: no material row is selected before keyboard navigation");
            Check(PressListShortcut(window, Key.Down, ModifierKeys.None, false) &&
                  object.ReferenceEquals(Field<MaterialRow>(window, "_selectedRow"), rows[0]) &&
                  rows[0].IsSelected,
                "ui: Down selects the first material row when nothing is selected");
            FlushDispatcher();
            DependencyObject keyboardSelectedContainer =
                (DependencyObject)rowsList.ItemContainerGenerator.ContainerFromItem(rows[0]);
            Border keyboardSelectedCard = FindDescendants<Border>(keyboardSelectedContainer).First();
            Check(((SolidColorBrush)keyboardSelectedCard.Background).Color == Color.FromRgb(0xE8, 0xF2, 0xEB),
                "ui: selecting a row visibly highlights its card");
            Check(PressListShortcut(window, Key.Down, ModifierKeys.None, false) &&
                  object.ReferenceEquals(Field<MaterialRow>(window, "_selectedRow"), rows[1]) &&
                  !rows[0].IsSelected && rows[1].IsSelected,
                "ui: Down moves selection to the next row and clears the old highlight");
            Check(PressListShortcut(window, Key.Up, ModifierKeys.None, false) &&
                  object.ReferenceEquals(Field<MaterialRow>(window, "_selectedRow"), rows[0]) &&
                  PressListShortcut(window, Key.Up, ModifierKeys.None, false) &&
                  object.ReferenceEquals(Field<MaterialRow>(window, "_selectedRow"), rows[0]),
                "ui: Up moves selection upward and stops at the first row");
            for (int i = 0; i < 15; i++)
            {
                PressListShortcut(window, Key.Down, ModifierKeys.None, false);
            }

            FlushDispatcher();
            rowsScroll.UpdateLayout();
            FlushDispatcher();
            Check(object.ReferenceEquals(Field<MaterialRow>(window, "_selectedRow"), rows[15]) &&
                  rows[15].IsSelected && rowsScroll.VerticalOffset > 0,
                "ui: selecting further down scrolls the highlighted row into view");
            for (int i = 0; i < 15; i++)
            {
                PressListShortcut(window, Key.Up, ModifierKeys.None, false);
            }

            FlushDispatcher();
            rowsScroll.UpdateLayout();
            FlushDispatcher();
            Check(object.ReferenceEquals(Field<MaterialRow>(window, "_selectedRow"), rows[0]) &&
                  rowsScroll.VerticalOffset == 0,
                "ui: moving keyboard selection back up returns the view to the top row");

            MaterialRow keyboardChecked = rows[0];
            bool rightHandled = PressListShortcut(window, Key.Right, ModifierKeys.None, false);
            FlushDispatcher();
            Check(rightHandled && rows[rows.Count - 1] == keyboardChecked && keyboardChecked.IsChecked &&
                  object.ReferenceEquals(Field<MaterialRow>(window, "_selectedRow"), rows[0]) &&
                  rows[0].IsSelected && !keyboardChecked.IsSelected &&
                  progress.Text == "已完成 1 / 29 项",
                "ui: Right checks the selected row, moves it to the checked tail and selects the next row");

            MaterialRow keyboardIgnoredFirst = rows[0];
            bool leftHandled = PressListShortcut(window, Key.Left, ModifierKeys.None, false);
            FlushDispatcher();
            Check(leftHandled && ignoredRows.Count == 1 && ignoredRows[0] == keyboardIgnoredFirst &&
                  !keyboardIgnoredFirst.IsChecked && rows.Count == 28 &&
                  object.ReferenceEquals(Field<MaterialRow>(window, "_selectedRow"), rows[0]) &&
                  rows[0].IsSelected,
                "ui: Left ignores the selected row and advances selection in the main list");

            MaterialRow keyboardIgnoredSecond = rows[0];
            PressListShortcut(window, Key.Left, ModifierKeys.None, false);
            FlushDispatcher();
            Check(ignoredRows.Count == 2 && ignoredRows[1] == keyboardIgnoredSecond &&
                  rows.Count == 27 &&
                  object.ReferenceEquals(Field<MaterialRow>(window, "_selectedRow"), rows[0]) &&
                  rows[0].IsSelected,
                "ui: repeated Left keeps ignoring the next selected row from the keyboard");

            ClickButton(window, ignoreTab);
            Check(Field<bool>(window, "_showIgnored") &&
                  Field<MaterialRow>(window, "_selectedRow") == null,
                "ui: switching to the ignore list clears the main-list keyboard selection");
            Check(PressListShortcut(window, Key.Down, ModifierKeys.None, false) &&
                  object.ReferenceEquals(Field<MaterialRow>(window, "_selectedRow"), ignoredRows[0]) &&
                  ignoredRows[0].IsSelected,
                "ui: Down selects the first row of the ignore list");
            MaterialRow keyboardRestoredChecked = ignoredRows[0];
            bool rightInIgnore = PressListShortcut(window, Key.Right, ModifierKeys.None, false);
            FlushDispatcher();
            Check(rightInIgnore && ignoredRows.Count == 1 && rows.Count == 28 &&
                  rows.Any(x => x.Name == keyboardRestoredChecked.Name && x.IsChecked) &&
                  object.ReferenceEquals(Field<MaterialRow>(window, "_selectedRow"), ignoredRows[0]) &&
                  ignoredRows[0].IsSelected && IsMainSorted(rows),
                "ui: Right in the ignore list restores the row as checked, advances selection and sorts the main list");

            MaterialRow keyboardCanceledIgnore = ignoredRows[0];
            bool leftInIgnore = PressListShortcut(window, Key.Left, ModifierKeys.None, false);
            FlushDispatcher();
            Check(leftInIgnore && ignoredRows.Count == 0 && rows.Count == 29 &&
                  rows.Any(x => x.Name == keyboardCanceledIgnore.Name && !x.IsChecked) &&
                  Field<MaterialRow>(window, "_selectedRow") == null &&
                  IsMainSorted(rows) && Field<bool>(window, "_scrollMainToTop"),
                "ui: Left in the ignore list cancels ignore, re-sorts the main list and clears the emptied selection");

            ClickButton(window, mainTab);
            FlushDispatcher();
            rowsScroll.UpdateLayout();
            FlushDispatcher();
            Check(!Field<bool>(window, "_showIgnored") && rows[0].Name == "石砖墙" &&
                  IsMainSorted(rows) && rowsScroll.VerticalOffset == 0 &&
                  Field<MaterialRow>(window, "_selectedRow") == null,
                "ui: after keyboard restores, the main list opens sorted from the highest requirement at the top");
            Check(PressListShortcut(window, Key.Down, ModifierKeys.None, false) &&
                  object.ReferenceEquals(Field<MaterialRow>(window, "_selectedRow"), rows[0]) &&
                  rows[0].IsSelected,
                "ui: Down selects the first row again in the refreshed main view");

            ClickButton(window, reset);
            Thread.Sleep(220);
            FlushDispatcher();
            ClickButton(window, Field<Button>(window, "_confirmResetButton"));
            FlushDispatcher();
            Check(rows.Count == 29 && ignoredRows.Count == 0 && CheckedCount(window) == 0 &&
                  rows[0].Name == "平滑石头台阶" &&
                  Field<MaterialRow>(window, "_selectedRow") == null,
                "ui: reset after keyboard actions restores the initial list and clears selection");

            DependencyObject mouseSelectContainer =
                (DependencyObject)rowsList.ItemContainerGenerator.ContainerFromItem(rows[1]);
            Border mouseSelectCard = FindDescendants<Border>(mouseSelectContainer).First();
            ClickRowBody(mouseSelectCard);
            Check(object.ReferenceEquals(Field<MaterialRow>(window, "_selectedRow"), rows[1]) &&
                  rows[1].IsSelected && !rows[0].IsSelected,
                "ui: clicking a material row with the mouse selects it");
            DependencyObject mouseSelectNameContainer =
                (DependencyObject)rowsList.ItemContainerGenerator.ContainerFromItem(rows[2]);
            TextBlock mouseSelectName = FindDescendants<TextBlock>(mouseSelectNameContainer)
                .First(x => x.Text == rows[2].Name);
            ClickRowBody(mouseSelectName);
            Check(object.ReferenceEquals(Field<MaterialRow>(window, "_selectedRow"), rows[2]) &&
                  rows[2].IsSelected && !rows[1].IsSelected,
                "ui: clicking the name text moves the mouse selection to that row");
            Invoke(window, "ClearSelectedRow");
            FlushDispatcher();

            // 2. Drive real routed Click events through the rendered row buttons.
            MaterialRow first = rows[0];
            ClickRow(window, first);
            Check(rows[rows.Count - 1] == first && first.IsChecked, "ui: clicking first circle checks it and moves it to the tail");
            Check(progress.Text == "已完成 1 / 29 项", "ui: progress text updates after first click");

            MaterialRow second = rows[0];
            ClickRow(window, second);
            Check(rows[rows.Count - 1] == second && rows[rows.Count - 2] == first,
                "ui: second checked row queues behind the first checked row");
            Check(CheckedCount(window) == 2, "ui: two rows are checked after two clicks");
            Check(rows.Count == 29 && rows.Select(x => x.Name).Distinct().Count() == 29,
                "ui: queue actions neither lose nor duplicate rows");
            rowsScroll.ScrollToEnd();
            FlushDispatcher();
            Render(window, Path.Combine(outputDirectory, "ui-queue.png"), clientWidth, clientHeight);
            rowsScroll.ScrollToTop();
            FlushDispatcher();

            // 3. Unchecking an older checked row also re-queues it at the absolute tail.
            ClickRow(window, first);
            Check(rows[rows.Count - 1] == first && !first.IsChecked, "ui: unchecking a checked row clears tick and moves it to tail");
            Check(rows[rows.Count - 2] == second && second.IsChecked, "ui: other checked row remains checked in its relative place");
            Check(progress.Text == "已完成 1 / 29 项", "ui: progress text updates after unchecking");

            // 4. Ignore four rows through the real ignore buttons, then use both ignore-list exits.
            for (int i = 0; i < 4; i++)
            {
                MaterialRow target = rows[0];
                ClickMainRowButton(window, target, "ignore");
            }

            Check(rows.Count == 25 && ignoredRows.Count == 4, "ui: ignoring four rows moves them out of the main queue");
            Check(Names(ignoredRows) == "石砖墙,石砖楼梯,铁轨,漏斗", "ui: ignored rows keep the order in which they were ignored");
            Check(rows.Count + ignoredRows.Count == 29 &&
                  rows.Concat(ignoredRows).Select(x => x.Name).Distinct().Count() == 29,
                "ui: ignore action neither loses nor duplicates material rows");
            Check(ignoredRows.All(x => !x.IsChecked), "ui: rows enter the ignore list unchecked");
            Check(ignoredRows.All(HasIconFile), "ui: ignored rows keep their material texture icons");
            Check(mainBadge.Text == "25" && ignoreBadge.Text == "4", "ui: menu badges update after ignoring");
            Check(progress.Text == "已完成 1 / 25 项", "ui: ignore rows no longer count toward main-list progress");
            Check(reset.IsEnabled, "ui: reset is enabled after queue and ignore changes");

            Button mainTickProbe = FindRowButton(rowsList, rows[0], "toggle");
            Point mainTickAt = mainTickProbe.TranslatePoint(new Point(0, 0), windowRoot);

            ClickButton(window, ignoreTab);
            Check(Field<bool>(window, "_showIgnored"), "ui: ignore-list menu opens the ignore view");
            Check(ignoredScroll.Visibility == Visibility.Visible && rowsScroll.Visibility == Visibility.Collapsed,
                "ui: ignore view shows ignored rows and hides the main queue");
            Check(ignoreSummaryPanel.Visibility == Visibility.Visible && progressPanel.Visibility == Visibility.Collapsed,
                "ui: ignore view replaces progress with ignore summary");
            Check(columnHeader.Visibility == Visibility.Visible && emptyState.Visibility == Visibility.Collapsed,
                "ui: ignore view shows columns and no empty placeholder while populated");
            Check(object.Equals(ignoreTab.Tag, "active") && !object.Equals(mainTab.Tag, "active"),
                "ui: ignore-list menu is highlighted as active");
            Check(hint.Visibility == Visibility.Collapsed,
                "ui: normal footer no longer shows the old how-to paragraph");
            Render(window, Path.Combine(outputDirectory, "ui-ignore.png"), clientWidth, clientHeight);

            ItemsControl ignoredList = Field<ItemsControl>(window, "_ignoredList");
            DependencyObject firstIgnoredContainer =
                (DependencyObject)ignoredList.ItemContainerGenerator.ContainerFromItem(ignoredRows[0]);
            TextBlock ignoredTotalText = FindDescendants<TextBlock>(firstIgnoredContainer).First(x => x.Text == "223");
            TextBlock ignoredStackText = FindDescendants<TextBlock>(firstIgnoredContainer).First(x => x.Text == "3x64+31");
            Check(Math.Abs(RightEdge(headerTotal, windowRoot) - RightEdge(ignoredTotalText, windowRoot)) < 0.51,
                "ui: requirement total header right-aligns with ignored row values");
            Check(Math.Abs(RightEdge(headerStack, windowRoot) - RightEdge(ignoredStackText, windowRoot)) < 0.51,
                "ui: stack header right-aligns with ignored row badges");
            ClickRowBody(FindDescendants<Border>(firstIgnoredContainer).First());
            Check(object.ReferenceEquals(Field<MaterialRow>(window, "_selectedRow"), ignoredRows[0]) &&
                  ignoredRows[0].IsSelected,
                "ui: clicking an ignored row with the mouse selects it");
            MaterialRow ignoredFirst = ignoredRows[0];
            Button ignoredTick = FindRowButton(ignoredList, ignoredFirst, "restore-checked");
            Button ignoredCancel = FindRowButton(ignoredList, ignoredFirst, "restore-unchecked");
            Point ignoredCancelAt = ignoredCancel.TranslatePoint(new Point(0, 0), windowRoot);
            Point ignoredTickAt = ignoredTick.TranslatePoint(new Point(0, 0), windowRoot);
            Check(ignoredCancelAt.X < ignoredTickAt.X &&
                  ignoredCancelAt.X < mainTickAt.X &&
                  Math.Abs(ignoredTickAt.X - mainTickAt.X) < 0.6 &&
                  AutomationProperties.GetName(ignoredTick).StartsWith("打勾并放回主列表 ", StringComparison.Ordinal),
                "ui: ignore row puts cancel-ignore to the left of the circle, matching the main-list ignore position");

            string ignoredFirstName = ignoredFirst.Name;
            ClickIgnoredRowButton(window, ignoredFirst, "restore-checked");
            Check(ignoredRows.Count == 3 && rows.Count == 26, "ui: ticking in ignore list moves the row back to main list");
            Check(rows.Any(x => x.Name == ignoredFirstName && x.IsChecked) &&
                  IsMainSorted(rows) && rows[0].Name == "平滑石头台阶",
                "ui: ignore-list tick restores the row into a freshly sorted main list with the largest material on top");
            Check(Field<bool>(window, "_showIgnored"), "ui: ignore view stays open after ticking a row");
            Check(progress.Text == "已完成 2 / 26 项", "ui: restored checked row counts toward main progress");
            Check(mainBadge.Text == "26" && ignoreBadge.Text == "3", "ui: menu badges update after checked restore");

            MaterialRow ignoredSecond = ignoredRows[0];
            string ignoredSecondName = ignoredSecond.Name;
            ClickIgnoredRowButton(window, ignoredSecond, "restore-unchecked");
            Check(ignoredRows.Count == 2 && rows.Count == 27, "ui: cancel-ignore moves the row back to main list");
            Check(rows.Any(x => x.Name == ignoredSecondName && !x.IsChecked) &&
                  IsMainSorted(rows) && rows[0].Name == "平滑石头台阶" && rows[rows.Count - 1].IsChecked,
                "ui: cancel-ignore re-sorts the main list and keeps unchecked materials ahead of checked ones");
            Check(CheckedCount(window) == 2, "ui: cancel-ignore does not add a completed mark");
            Check(mainBadge.Text == "27" && ignoreBadge.Text == "2", "ui: menu badges update after cancel-ignore");

            ClickButton(window, mainTab);
            Check(!Field<bool>(window, "_showIgnored"), "ui: material-list menu returns to main view");
            Check(rowsScroll.Visibility == Visibility.Visible && ignoredScroll.Visibility == Visibility.Collapsed,
                "ui: main view shows main rows and hides ignored rows");
            Check(progressPanel.Visibility == Visibility.Visible && ignoreSummaryPanel.Visibility == Visibility.Collapsed &&
                  emptyState.Visibility == Visibility.Collapsed,
                "ui: main view restores progress panel");
            FlushDispatcher();
            rowsScroll.UpdateLayout();
            FlushDispatcher();
            Check(rowsScroll.ScrollableHeight > 0 && rowsScroll.VerticalOffset == 0 &&
                  rows[0].Name == "平滑石头台阶" && IsMainSorted(rows),
                "ui: returning to main view shows the re-sorted list from the highest requirement at the top");
            Render(window, Path.Combine(outputDirectory, "ui-restored.png"), clientWidth, clientHeight);

            ClickButton(window, ignoreTab);
            string activeFolder = Field<string>(window, "_folder");
            string activeFilePath = Field<MaterialFileEntry>(window, "_currentFile").FullPath;
            Invoke(window, "OpenFolder", activeFolder, activeFilePath);
            FlushDispatcher();
            Check(Field<bool>(window, "_showIgnored"), "ui: refreshing the same TXT keeps the ignore view open");
            Check(ignoredRows.Count == 2 && rows.Count == 27 && CheckedCount(window) == 2,
                "ui: refresh restores main queue, checked marks and ignored rows");
            Check(rows.Any(x => x.Name == ignoredSecondName && !x.IsChecked) &&
                  IsMainSorted(rows) && rows[0].Name == "平滑石头台阶",
                "ui: refreshed queue preserves the sorted restore result");
            ClickButton(window, mainTab);
            Check(!Field<bool>(window, "_showIgnored") && rows.Count == 27 && ignoredRows.Count == 2,
                "ui: refreshed state remains usable in main view");

            // 5. Reset uses a real confirmation overlay and clears queue, ticks and ignored rows.
            ClickButton(window, reset);
            Thread.Sleep(220);
            FlushDispatcher();
            Grid overlay = Field<Grid>(window, "_confirmOverlay");
            Check(overlay.Visibility == Visibility.Visible, "ui: reset opens the confirmation overlay");
            Render(window, Path.Combine(outputDirectory, "ui-confirm.png"), clientWidth, clientHeight);
            Button confirmReset = Field<Button>(window, "_confirmResetButton");
            ClickButton(window, confirmReset);
            Check(rows[0].Name == "平滑石头台阶" && rows[rows.Count - 1].Name == "雕刻南瓜",
                "ui: confirmed reset restores original TXT order");
            Check(ignoredRows.Count == 0, "ui: confirmed reset clears the ignore list");
            Check(CheckedCount(window) == 0, "ui: confirmed reset clears all ticks");
            Check(Field<TextBlock>(window, "_ignoreTabBadgeText").Text == "0" &&
                  Field<TextBlock>(window, "_mainTabBadgeText").Text == "29",
                "ui: confirmed reset updates menu badges");
            Check(overlay.Visibility == Visibility.Collapsed, "ui: confirmation closes after reset");
            Check(!reset.IsEnabled, "ui: reset disables again when list is pristine");

            // 5b. The top update button reloads and sorts both queues descending; checked rows stay last.
            MaterialRow lowChecked = rows.Single(x => x.Name == "线");
            ClickRow(window, lowChecked);
            MaterialRow highChecked = rows.Single(x => x.Name == "石砖墙");
            ClickRow(window, highChecked);
            MaterialRow smallIgnored = rows.Single(x => x.Name == "铁轨");
            ClickMainRowButton(window, smallIgnored, "ignore");
            MaterialRow largeIgnored = rows.Single(x => x.Name == "平滑石头台阶");
            ClickMainRowButton(window, largeIgnored, "ignore");

            string expectedActiveOrder = string.Join(",",
                rows.Where(x => !x.IsChecked).OrderByDescending(x => x.Total)
                    .Concat(rows.Where(x => x.IsChecked).OrderByDescending(x => x.Total))
                    .Select(x => x.Name + (x.IsChecked ? "*" : "")).ToArray());
            string expectedIgnoredOrder = string.Join(",",
                ignoredRows.OrderByDescending(x => x.Total).Select(x => x.Name).ToArray());
            Button updateButton = Field<Button>(window, "_refreshButton");
            Check(updateButton.ToolTip.ToString().IndexOf("需求总数", StringComparison.Ordinal) >= 0 &&
                  updateButton.ToolTip.ToString().IndexOf("已勾选项留在末尾", StringComparison.Ordinal) >= 0,
                "ui: top update button explains descending sort and checked-at-tail rule");

            ClickButton(window, updateButton);
            FlushDispatcher();
            Check(Names(rows) == expectedActiveOrder,
                "ui: update sorts main queue descending with checked rows last");
            Check(Names(ignoredRows) == expectedIgnoredOrder,
                "ui: update sorts ignored queue descending");
            Check(ignoredRows[0].Name == "平滑石头台阶" && ignoredRows[1].Name == "铁轨",
                "ui: ignore queue puts the larger requirement before the smaller one");
            Check(rows[rows.Count - 2].Name == "石砖墙" && rows[rows.Count - 2].IsChecked &&
                  rows[rows.Count - 1].Name == "线" && rows[rows.Count - 1].IsChecked,
                "ui: checked suffix is itself descending and remains at the main tail");
            Check(CheckedCount(window) == 2 && ignoredRows.Count == 2 && rows.Count == 27,
                "ui: update sort preserves checked and ignored membership");
            Check(rowsScroll.VerticalOffset == 0,
                "ui: update sort returns the main list to its top");

            Invoke(window, "OpenFolder", activeFolder, activeFilePath);
            FlushDispatcher();
            Check(Names(rows) == expectedActiveOrder && Names(ignoredRows) == expectedIgnoredOrder,
                "ui: sorted order persists when the current TXT is reopened");

            ClickButton(window, ignoreTab);
            ClickButton(window, updateButton);
            FlushDispatcher();
            Check(Field<bool>(window, "_showIgnored") && Names(rows) == expectedActiveOrder &&
                  Names(ignoredRows) == expectedIgnoredOrder,
                "ui: update sorts both queues while keeping the ignore view open");
            Check(ignoredScroll.VerticalOffset == 0,
                "ui: update sort returns the ignore list to its top");
            ClickButton(window, mainTab);

            // 6. Scan a folder with two TXT files, choose another file, and check error/empty states.
            string multi = Path.Combine(scratch, "multi");
            Directory.CreateDirectory(multi);
            string newer = MakeCopyOfSample(fixture, multi, "b_newer.txt", new DateTime(2026, 2, 2, 0, 0, 0, DateTimeKind.Utc));
            string older = MakeCopyOfSample(fixture, multi, "a_older.TXT", new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            File.WriteAllText(Path.Combine(multi, "ignore.json"), "{}", Encoding.UTF8);
            Invoke(window, "OpenFolder", multi, null);
            Render(window, Path.Combine(outputDirectory, "ui-multi.png"), clientWidth, clientHeight);
            List<MaterialFileEntry> files = Field<List<MaterialFileEntry>>(window, "_files");
            Check(files.Count == 2, "ui: choosing a folder finds both TXT files and ignores JSON");
            Check(files[0].FullPath == newer && files[1].FullPath == older, "ui: folder scan sorts newest modification first");
            Check(fileName.Text == "示例投影" && object.Equals(fileButton.ToolTip, "b_newer.txt"),
                "ui: newest projection title is selected automatically and filename stays in tooltip");

            // Build the real dropdown content without opening a desktop Popup, then choose
            // the second file through its actual option-button Click handler.
            Popup popup = (Popup)Invoke(window, "CreateFilePopup");
            FrameworkElement popupRoot = (FrameworkElement)popup.Child;
            popupRoot.Measure(new Size(popupRoot.Width, double.PositiveInfinity));
            popupRoot.Arrange(new Rect(0, 0, popupRoot.Width, popupRoot.DesiredSize.Height));
            popupRoot.UpdateLayout();
            FlushDispatcher();
            List<Button> options = FindDescendants<Button>(popupRoot);
            Check(options.Count == 2, "ui: dropdown builds one option button per TXT");
            Check(AutomationProperties.GetName(options[0]) == "选择投影 示例投影" &&
                  AutomationProperties.GetName(options[1]) == "选择投影 示例投影" &&
                  object.Equals(options[0].ToolTip, "b_newer.txt") &&
                  object.Equals(options[1].ToolTip, "a_older.TXT"),
                "ui: dropdown shows projection titles and reveals TXT filenames only in option tooltips");
            RenderElement(popupRoot, Path.Combine(outputDirectory, "ui-files.png"),
                (Brush)new BrushConverter().ConvertFromString("#F3EFE6"));
            ClickButton(window, options[1]);
            FlushDispatcher();
            Check(fileName.Text == "示例投影" && object.Equals(fileButton.ToolTip, "a_older.TXT"),
                "ui: selecting another TXT switches projection/file tooltip and displayed list");
            Check(rows.Count == 29, "ui: second TXT loads its material rows");
            string movedName = rows[0].Name;
            ClickRow(window, rows[0]);
            Check(rows[rows.Count - 1].Name == movedName && rows[rows.Count - 1].IsChecked,
                "ui: row moves to tail and is persisted for the alternate TXT");
            Invoke(window, "OpenFolder", multi, older);
            FlushDispatcher();
            Check(Field<TextBlock>(window, "_fileNameText").Text == "示例投影" &&
                  object.Equals(fileButton.ToolTip, "a_older.TXT"),
                "ui: re-scan keeps the previously selected TXT behind its projection title");
            Check(rows[rows.Count - 1].Name == movedName && rows[rows.Count - 1].IsChecked,
                "ui: re-scan restores saved queue order and tick");

            // 7. Ignore every row of a tiny TXT and verify both custom empty states and their CTA.
            string tiny = Path.Combine(scratch, "tiny");
            Directory.CreateDirectory(tiny);
            string[] tinyLines =
            {
                "+------+-------+",
                "| 放置原理图'小清单'的材料列表 |",
                "+------+-------+",
                "| Item | Total | Missing |",
                "+------+-------+",
                "| 石头 | 130 | 0 |",
                "| 沙子 | 4 | 0 |",
                "| 木头 | 64 | 0 |",
                "+------+-------+"
            };
            File.WriteAllLines(Path.Combine(tiny, "tiny_list.txt"), tinyLines, new UTF8Encoding(false));
            Invoke(window, "OpenFolder", tiny, null);
            FlushDispatcher();
            Check(rows.Count == 3, "ui: tiny folder loads its three-row TXT");
            while (rows.Count > 0)
            {
                ClickMainRowButton(window, rows[0], "ignore");
            }

            Render(window, Path.Combine(outputDirectory, "ui-main-empty.png"), clientWidth, clientHeight);
            Check(ignoredRows.Count == 3 && rows.Count == 0, "ui: ignoring every row empties the main queue");
            Check(Field<bool>(window, "_showIgnored") == false && rowsScroll.Visibility == Visibility.Collapsed &&
                  emptyState.Visibility == Visibility.Visible && columnHeader.Visibility == Visibility.Collapsed,
                "ui: empty main queue shows an empty-state panel");
            Check(Field<TextBlock>(window, "_emptyTitle").Text == "主列表里暂时没有材料",
                "ui: all-ignored main state has a dedicated explanation");
            Check((string)Field<Button>(window, "_emptyButton").Content == "查看忽略列表",
                "ui: all-ignored main state offers a shortcut to ignore list");
            Check(progress.Text == "主队列为空", "ui: progress reads empty when all materials are ignored");
            Check(Field<TextBlock>(window, "_mainTabBadgeText").Text == "0" &&
                  Field<TextBlock>(window, "_ignoreTabBadgeText").Text == "3" && reset.IsEnabled,
                "ui: all-ignored state updates badges and enables reset");

            ClickButton(window, Field<Button>(window, "_emptyButton"));
            Check(Field<bool>(window, "_showIgnored") && ignoredRows.Count == 3 &&
                  ignoredScroll.Visibility == Visibility.Visible,
                "ui: all-ignored CTA opens the populated ignore list");
            Render(window, Path.Combine(outputDirectory, "ui-all-ignored.png"), clientWidth, clientHeight);
            ClickButton(window, mainTab);
            ClickButton(window, reset);
            Thread.Sleep(220);
            FlushDispatcher();
            ClickButton(window, Field<Button>(window, "_confirmResetButton"));
            Check(rows.Count == 3 && ignoredRows.Count == 0 && !Field<bool>(window, "_showIgnored") &&
                  emptyState.Visibility == Visibility.Collapsed,
                "ui: reset from all-ignored state restores all rows and main view");

            // 8. A folder with CSV and TXT exports: CSV is selected newest-first and shows its full file name.
            string csvFolder = Path.Combine(scratch, "csv_mixed");
            Directory.CreateDirectory(csvFolder);
            string csvName = "material_list_2026-12-30_17.45.28.csv";
            string csvPath = Path.Combine(csvFolder, csvName);
            string csvSource = Path.Combine(root, "tests\\fixtures\\material_list_sample.csv");
            File.Copy(csvSource, csvPath, true);
            File.SetLastWriteTimeUtc(csvPath, new DateTime(2026, 3, 3, 0, 0, 0, DateTimeKind.Utc));
            string mixedTxt = Path.Combine(csvFolder, "older_list.txt");
            File.Copy(fixture, mixedTxt, true);
            File.SetLastWriteTimeUtc(mixedTxt, new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc));
            Invoke(window, "OpenFolder", csvFolder, null);
            FlushDispatcher();
            Render(window, Path.Combine(outputDirectory, "ui-csv.png"), clientWidth, clientHeight);
            Check(rows.Count == 5 && rows[0].Name == "白色混凝土" && rows[0].Total == 4273L,
                "ui: newer CSV material list loads and replaces the previous TXT rows");
            Check(fileName.Text == csvName && object.Equals(fileButton.ToolTip, csvName),
                "ui: CSV selector shows the full .csv file name because it has no projection title");
            Check(progress.Text == "已完成 0 / 5 项", "ui: CSV list resets progress to its five rows");

            Popup csvPopup = (Popup)Invoke(window, "CreateFilePopup");
            FrameworkElement csvPopupRoot = (FrameworkElement)csvPopup.Child;
            csvPopupRoot.Measure(new Size(csvPopupRoot.Width, double.PositiveInfinity));
            csvPopupRoot.Arrange(new Rect(0, 0, csvPopupRoot.Width, csvPopupRoot.DesiredSize.Height));
            csvPopupRoot.UpdateLayout();
            FlushDispatcher();
            List<Button> mixedOptions = FindDescendants<Button>(csvPopupRoot);
            Check(mixedOptions.Count == 2 &&
                  AutomationProperties.GetName(mixedOptions[0]) == "选择投影 " + csvName &&
                  AutomationProperties.GetName(mixedOptions[1]) == "选择投影 示例投影" &&
                  object.Equals(mixedOptions[0].ToolTip, csvName) &&
                  object.Equals(mixedOptions[1].ToolTip, "older_list.txt"),
                "ui: mixed TXT/CSV dropdown shows CSV filename for CSV and projection title for TXT");
            ClickButton(window, mixedOptions[1]);
            FlushDispatcher();
            Check(fileName.Text == "示例投影" && rows.Count == 29 &&
                  object.Equals(fileButton.ToolTip, "older_list.txt"),
                "ui: selecting the TXT in a mixed folder still shows its projection title");

            string empty = Path.Combine(scratch, "empty");
            Directory.CreateDirectory(empty);
            File.WriteAllText(Path.Combine(empty, "readme.json"), "{}", Encoding.UTF8);
            Invoke(window, "OpenFolder", empty, null);
            Render(window, Path.Combine(outputDirectory, "ui-empty.png"), clientWidth, clientHeight);
            Check(Field<TextBlock>(window, "_emptyTitle").Text == "这个文件夹里没有材料清单", "ui: folder without material lists shows explanatory empty state");
            Check(!Field<Button>(window, "_fileButton").IsEnabled, "ui: file selector disables when no TXT or CSV exists");
            Check(!ignoreTab.IsEnabled, "ui: ignore-list menu disables when no list is loaded");

            string broken = Path.Combine(scratch, "broken");
            Directory.CreateDirectory(broken);
            File.WriteAllText(Path.Combine(broken, "bad.txt"), "这不是材料列表。", Encoding.UTF8);
            Invoke(window, "OpenFolder", broken, null);
            Render(window, Path.Combine(outputDirectory, "ui-error.png"), clientWidth, clientHeight);
            Check(Field<TextBlock>(window, "_emptyTitle").Text == "这份清单暂时读不出来", "ui: malformed TXT shows readable error state");
            Check((string)Field<Button>(window, "_emptyButton").Content == "重新读取", "ui: parse error offers retry action");
            Check(Field<TextBlock>(window, "_emptyDesc").Text.IndexOf("没有找到可识别的材料行", StringComparison.Ordinal) >= 0,
                "ui: parse error explains how to fix the TXT");
            Check(!ignoreTab.IsEnabled, "ui: ignore-list menu stays disabled for a malformed TXT");
            Check(fileName.Text == "bad.txt" && object.Equals(fileButton.ToolTip, "bad.txt"),
                "ui: unreadable TXT falls back to showing its real filename");

            app.Shutdown();
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine("UNHANDLED  " + ex);
        }
        finally
        {
            try
            {
                if (Directory.Exists(scratch))
                {
                    Directory.Delete(scratch, true);
                }
            }
            catch
            {
            }

            try
            {
                if (publicDemoRoot != null && Directory.Exists(publicDemoRoot))
                {
                    Directory.Delete(publicDemoRoot, true);
                }
            }
            catch
            {
            }
        }

        Console.WriteLine();
        Console.WriteLine("UI result: " + _passed + " passed, " + _failed + " failed");
        return _failed == 0 ? 0 : 1;
    }
}
