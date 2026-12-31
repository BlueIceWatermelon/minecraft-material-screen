using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MaterialScreen
{
    /// <summary>An opaque warm-paper dialog that matches the main window's normal appearance.</summary>
    internal sealed class TextureErrorDialog : Window
    {
        private static readonly FontFamily UiFont = new FontFamily("Microsoft YaHei UI");
        private static readonly FontFamily IconFont = new FontFamily("Segoe MDL2 Assets");
        private static readonly SolidColorBrush CanvasBrush = MakeBrush("#F3EFE6");
        private static readonly SolidColorBrush SurfaceBrush = MakeBrush("#FFFDF8");
        private static readonly SolidColorBrush InkBrush = MakeBrush("#203028");
        private static readonly SolidColorBrush InkSoftBrush = MakeBrush("#3A4A41");
        private static readonly SolidColorBrush MutedBrush = MakeBrush("#7B8278");
        private static readonly SolidColorBrush FaintBrush = MakeBrush("#999B91");
        private static readonly SolidColorBrush CardBorderBrush = MakeBrush("#E5DED1");
        private static readonly SolidColorBrush FrameBrush = MakeBrush("#DDD5C6");
        private static readonly SolidColorBrush ErrorBrush = MakeBrush("#A2543D");
        private static readonly SolidColorBrush ErrorSoftBrush = MakeBrush("#F6EAE3");
        private static readonly SolidColorBrush DetailBrush = MakeBrush("#F8F4EB");
        private static readonly SolidColorBrush DetailBorderBrush = MakeBrush("#E6DCCD");

        private readonly Button _okButton;

        public TextureErrorDialog(Window owner, string message)
        {
            Resources = MainWindow.LoadUiResources();
            Title = "贴图加载出错";
            Width = 470;
            SizeToContent = SizeToContent.Height;
            MinHeight = 250;
            ResizeMode = ResizeMode.NoResize;
            WindowStyle = WindowStyle.None;
            ShowInTaskbar = false;
            WindowStartupLocation = owner != null && owner.IsVisible
                ? WindowStartupLocation.CenterOwner
                : WindowStartupLocation.CenterScreen;
            Background = CanvasBrush;
            FontFamily = UiFont;
            FontSize = 13;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            if (owner != null && owner.IsVisible)
            {
                Owner = owner;
                if (owner.Icon != null)
                {
                    Icon = owner.Icon;
                }

                Topmost = owner.Topmost;
            }

            string lead;
            string detail;
            string footer;
            SplitMessage(message, out lead, out detail, out footer);
            Content = BuildContent(lead, detail, footer);
            _okButton = FindOkButton();

            Loaded += delegate
            {
                if (_okButton != null)
                {
                    _okButton.Focus();
                }
            };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    Close();
                    e.Handled = true;
                }
            };
        }

        private Border BuildContent(string lead, string detail, string footer)
        {
            Grid frame = new Grid { Margin = new Thickness(24, 18, 24, 20) };
            frame.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            frame.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            frame.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Grid header = new Grid
            {
                Height = 42,
                Background = Brushes.Transparent
            };
            header.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                if (e.LeftButton == MouseButtonState.Pressed)
                {
                    try
                    {
                        DragMove();
                    }
                    catch (InvalidOperationException)
                    {
                    }
                }
            };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Grid mark = new Grid { Width = 38, Height = 38 };
            mark.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = ErrorSoftBrush
            });
            TextBlock errorGlyph = MakeGlyph("\uE783", 18, ErrorBrush);
            mark.Children.Add(errorGlyph);
            Grid.SetColumn(mark, 0);
            header.Children.Add(mark);

            StackPanel titleStack = new StackPanel
            {
                Margin = new Thickness(11, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            titleStack.Children.Add(MakeText("贴图加载出错", 19.5, InkBrush, FontWeights.Bold));
            TextBlock subtitle = MakeText("LITEMATICA  ·  贴图加载", 9.3, FaintBrush, FontWeights.SemiBold);
            subtitle.Margin = new Thickness(1, 2, 0, 0);
            titleStack.Children.Add(subtitle);
            Grid.SetColumn(titleStack, 1);
            header.Children.Add(titleStack);

            Button closeButton = new Button
            {
                Style = (Style)FindResource("LinkButtonStyle"),
                Width = 36,
                Height = 36,
                Padding = new Thickness(0),
                Content = MakeGlyph("\uE8BB", 13, InkSoftBrush),
                ToolTip = "关闭",
                VerticalAlignment = VerticalAlignment.Center
            };
            closeButton.Click += delegate { Close(); };
            AutomationProperties.SetName(closeButton, "关闭");
            Grid.SetColumn(closeButton, 2);
            header.Children.Add(closeButton);
            Grid.SetRow(header, 0);
            frame.Children.Add(header);

            Border card = new Border
            {
                Background = SurfaceBrush,
                BorderBrush = CardBorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(18, 16, 18, 16),
                Margin = new Thickness(0, 16, 0, 0)
            };
            StackPanel body = new StackPanel();
            TextBlock leadText = MakeText(lead, 13.2, InkBrush, FontWeights.Normal);
            leadText.TextWrapping = TextWrapping.Wrap;
            leadText.LineHeight = 22;
            body.Children.Add(leadText);

            if (!string.IsNullOrWhiteSpace(detail))
            {
                Border detailBox = new Border
                {
                    Background = DetailBrush,
                    BorderBrush = DetailBorderBrush,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(11, 8, 11, 9),
                    Margin = new Thickness(0, 12, 0, 0)
                };
                StackPanel detailStack = new StackPanel();
                TextBlock detailLabel = MakeText("具体信息", 10.5, MutedBrush, FontWeights.SemiBold);
                detailStack.Children.Add(detailLabel);
                TextBlock detailText = MakeText(detail, 12, InkSoftBrush, FontWeights.Normal);
                detailText.TextWrapping = TextWrapping.Wrap;
                detailText.LineHeight = 19;
                detailText.Margin = new Thickness(0, 4, 0, 0);
                detailStack.Children.Add(detailText);
                detailBox.Child = detailStack;
                body.Children.Add(detailBox);
            }

            if (!string.IsNullOrWhiteSpace(footer))
            {
                TextBlock countText = MakeText(footer, 11.5, MutedBrush, FontWeights.Normal);
                countText.TextWrapping = TextWrapping.Wrap;
                countText.LineHeight = 19;
                countText.Margin = new Thickness(0, 11, 0, 0);
                body.Children.Add(countText);
            }

            card.Child = body;
            Grid.SetRow(card, 1);
            frame.Children.Add(card);

            Grid footerRow = new Grid
            {
                Margin = new Thickness(0, 16, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            Button okButton = new Button
            {
                Style = (Style)FindResource("PrimaryButtonStyle"),
                Content = "知道了",
                MinWidth = 96,
                Height = 36,
                Padding = new Thickness(18, 0, 18, 0),
                IsDefault = true,
                VerticalAlignment = VerticalAlignment.Center
            };
            okButton.Click += delegate { Close(); };
            AutomationProperties.SetName(okButton, "知道了");
            footerRow.Children.Add(okButton);
            Grid.SetRow(footerRow, 2);
            frame.Children.Add(footerRow);

            Border outer = new Border
            {
                Background = CanvasBrush,
                BorderBrush = FrameBrush,
                BorderThickness = new Thickness(2),
                Child = frame
            };
            return outer;
        }

        private Button FindOkButton()
        {
            FrameworkElement root = Content as FrameworkElement;
            return root == null ? null : FindButton(root);
        }

        private static Button FindButton(DependencyObject parent)
        {
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, i);
                Button button = child as Button;
                if (button != null && object.Equals(button.Content, "知道了"))
                {
                    return button;
                }

                Button deeper = FindButton(child);
                if (deeper != null)
                {
                    return deeper;
                }
            }

            return null;
        }

        private static void SplitMessage(string message, out string lead, out string detail, out string footer)
        {
            lead = string.IsNullOrWhiteSpace(message)
                ? "读取本机 Minecraft 贴图时遇到错误。"
                : message.Trim();
            detail = null;
            footer = null;
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            string[] paragraphs = message.Split(new string[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries);
            if (paragraphs.Length == 0)
            {
                return;
            }

            lead = paragraphs[0].Trim();
            List<string> rest = new List<string>();
            for (int i = 1; i < paragraphs.Length; i++)
            {
                string paragraph = paragraphs[i].Trim();
                if (paragraph.Length == 0)
                {
                    continue;
                }

                const string prefix = "具体信息：";
                if (paragraph.StartsWith(prefix, StringComparison.Ordinal))
                {
                    detail = paragraph.Substring(prefix.Length).Trim();
                }
                else
                {
                    rest.Add(paragraph);
                }
            }

            if (rest.Count > 0)
            {
                footer = string.Join("\n\n", rest.ToArray());
            }
        }

        private static TextBlock MakeText(string text, double size, Brush color, FontWeight weight)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = size,
                Foreground = color,
                FontWeight = weight,
                FontFamily = UiFont,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private static TextBlock MakeGlyph(string code, double size, Brush color)
        {
            return new TextBlock
            {
                Text = code,
                FontFamily = IconFont,
                FontSize = size,
                Foreground = color,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private static SolidColorBrush MakeBrush(string hex)
        {
            SolidColorBrush brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            brush.Freeze();
            return brush;
        }
    }
}
