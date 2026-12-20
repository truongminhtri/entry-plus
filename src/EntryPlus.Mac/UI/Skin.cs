using System;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace EntryPlus.UI
{
    /// <summary>Dark theme: the colours of the Windows build, with Avalonia controls.</summary>
    public static class Skin
    {
        public static readonly Color Back = Color.FromRgb(20, 23, 28);
        public static readonly Color Panel = Color.FromRgb(28, 33, 40);
        public static readonly Color Field = Color.FromRgb(36, 42, 51);
        public static readonly Color Border = Color.FromRgb(55, 63, 75);
        public static readonly Color Text = Color.FromRgb(230, 232, 235);
        public static readonly Color Dim = Color.FromRgb(154, 164, 178);
        public static readonly Color Accent = Color.FromRgb(45, 127, 249);
        public static readonly Color Hover = Color.FromRgb(33, 39, 47);
        public static readonly Color Good = Color.FromRgb(63, 185, 80);
        public static readonly Color Bad = Color.FromRgb(248, 81, 73);
        public static readonly Color Warn = Color.FromRgb(210, 153, 34);

        public const double Body = 13;
        public const double Small = 11.5;
        public const double Heading = 19;

        public static readonly FontFamily Mono = new FontFamily("Menlo, Monaco, Courier New");

        public static IBrush B(Color c)
        {
            return new SolidColorBrush(c);
        }

        public static TextBlock Label(string text, double size = Body, Color? color = null, bool bold = false)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = size,
                Foreground = B(color ?? Text),
                FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        public static TextBlock Bold(string text, Color? color = null)
        {
            return Label(text, Body, color, true);
        }

        public static Button Button(string text, bool primary = false)
        {
            var b = new Button
            {
                Content = text,
                FontSize = Body,
                MinHeight = 34,
                Padding = new Thickness(16, 6),
                CornerRadius = new CornerRadius(6),
                VerticalContentAlignment = VerticalAlignment.Center,
                HorizontalContentAlignment = HorizontalAlignment.Center,
            };
            if (primary)
            {
                b.Classes.Add("accent");
            }
            return b;
        }

        public static CheckBox Check(string text, bool on)
        {
            return new CheckBox { Content = text, IsChecked = on, FontSize = Body, Foreground = B(Text) };
        }

        public static TextBox TextBox(double width = 220)
        {
            return new TextBox { Width = width, FontSize = Body, Background = B(Field), VerticalContentAlignment = VerticalAlignment.Center };
        }

        /// <summary>Read-only multi-line field for results and notes.</summary>
        public static TextBox Output()
        {
            return new TextBox
            {
                IsReadOnly = true,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                FontFamily = Mono,
                FontSize = 12,
                Background = B(Back),
                VerticalAlignment = VerticalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Top,
                MinHeight = 80,
            };
        }

        public static Border Card(Control content, double padding = 16)
        {
            return new Border
            {
                Background = B(Panel),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(padding),
                Child = content,
            };
        }

        public static Bitmap? Logo()
        {
            using Stream? s = typeof(Skin).Assembly.GetManifestResourceStream("EntryPlus.png");
            return s == null ? null : new Bitmap(s);
        }
    }

    /// <summary>State tile: small title, value on up to two lines, coloured bar on the left.</summary>
    public sealed class StatusTile : Border
    {
        private readonly TextBlock _value;
        private readonly Border _bar;

        public StatusTile(string title)
        {
            Background = Skin.B(Skin.Panel);
            CornerRadius = new CornerRadius(8);
            Margin = new Thickness(0, 0, 10, 0);
            _bar = new Border { Width = 4, CornerRadius = new CornerRadius(2), Background = Skin.B(Skin.Dim), Margin = new Thickness(0, 0, 10, 0) };
            _value = Skin.Bold("");
            _value.TextTrimming = TextTrimming.CharacterEllipsis;
            _value.MaxLines = 3;
            var stack = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            stack.Children.Add(Skin.Label(title, Skin.Small, Skin.Dim));
            stack.Children.Add(_value);
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(10, 8, 10, 8) };
            g.Children.Add(_bar);
            Grid.SetColumn(stack, 1);
            g.Children.Add(stack);
            Child = g;
        }

        public string Value
        {
            get { return _value.Text ?? ""; }
            set
            {
                _value.Text = value;
                ToolTip.SetTip(this, value);
            }
        }

        public Color Accent
        {
            set { _bar.Background = Skin.B(value); }
        }
    }

    public sealed class LogLine
    {
        public LogLine(string text, Color color)
        {
            Text = text;
            Color = color;
        }

        public string Text { get; }

        public Color Color { get; }
    }
}
