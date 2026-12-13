using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ShortcutLauncher
{
    /// <summary>
    /// Shared dark-theme WPF control builders and color helpers.
    /// </summary>
    public static class UiHelpers
    {
        public static Color ParseColor(string hex, string fallbackHex)
        {
            try
            {
                if (!string.IsNullOrEmpty(hex))
                {
                    return (Color)ColorConverter.ConvertFromString(hex);
                }
            }
            catch { }
            return (Color)ColorConverter.ConvertFromString(fallbackHex);
        }

        public static SolidColorBrush Brush(string hex)
        {
            SolidColorBrush b = new SolidColorBrush(ParseColor(hex, "#3B82F6"));
            b.Freeze();
            return b;
        }

        public static SolidColorBrush Brush(string hex, double opacity)
        {
            Color c = ParseColor(hex, "#3B82F6");
            byte alpha = (byte)Math.Max(0, Math.Min(255, (int)(opacity * 255)));
            SolidColorBrush b = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
            b.Freeze();
            return b;
        }

        public static Button CreateStyledButton(string text, string bgHex, string hoverHex, string fgHex, int paddingX, int paddingY)
        {
            SolidColorBrush normalBg = Brush(bgHex);
            SolidColorBrush hoverBg = Brush(hoverHex);

            Button btn = new Button
            {
                Content = text,
                Foreground = Brush(fgHex),
                Background = normalBg,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(paddingX, paddingY, paddingX, paddingY),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand
            };

            ControlTemplate template = new ControlTemplate(typeof(Button));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.Name = "btnBorder";
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));

            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(presenter);

            template.VisualTree = border;
            btn.Template = template;

            btn.MouseEnter += delegate { btn.Background = hoverBg; };
            btn.MouseLeave += delegate { btn.Background = normalBg; };
            return btn;
        }

        public static TextBox CreateDarkTextBox(string initialText, double fontSize)
        {
            TextBox tb = new TextBox
            {
                Text = initialText ?? string.Empty,
                FontSize = fontSize,
                Foreground = Brush("#F8FAFC"),
                Background = Brush("#0F172A"),
                BorderBrush = Brush("#334155"),
                BorderThickness = new Thickness(1),
                CaretBrush = Brush("#38BDF8"),
                Padding = new Thickness(10, 7, 10, 7),
                VerticalContentAlignment = VerticalAlignment.Center
            };

            ControlTemplate template = new ControlTemplate(typeof(TextBox));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));

            FrameworkElementFactory scroll = new FrameworkElementFactory(typeof(ScrollViewer));
            scroll.Name = "PART_ContentHost";
            scroll.SetValue(FrameworkElement.MarginProperty, new Thickness(2));
            border.AppendChild(scroll);

            template.VisualTree = border;
            tb.Template = template;

            tb.GotFocus += delegate { tb.BorderBrush = Brush("#38BDF8"); };
            tb.LostFocus += delegate { tb.BorderBrush = Brush("#334155"); };
            return tb;
        }

        public static TextBlock CreateFieldLabel(string text)
        {
            return new TextBlock
            {
                Text = text,
                Foreground = Brush("#CBD5E1"),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 8, 0, 4)
            };
        }

        public static Border CreatePillBadge(string text, string bgHex, string borderHex, string fgHex, double fontSize)
        {
            Border pill = new Border
            {
                Background = Brush(bgHex),
                BorderBrush = Brush(borderHex),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(6, 2, 6, 2),
                VerticalAlignment = VerticalAlignment.Center
            };
            pill.Child = new TextBlock
            {
                Text = text,
                Foreground = Brush(fgHex),
                FontSize = fontSize,
                FontWeight = FontWeights.Bold
            };
            return pill;
        }
    }
}
