using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using EntryPlus.Core;

namespace EntryPlus.UI
{
    public enum MsgKind
    {
        Info,
        Warning,
        Error,
        Question,
    }

    /// <summary>Modal windows of the theme: message, yes/no, type-a-word confirmation, version notes.</summary>
    internal static class Dialogs
    {
        private static Window Frame(string title, double width)
        {
            return new Window
            {
                Title = title,
                Width = width,
                SizeToContent = SizeToContent.Height,
                CanResize = false,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = Skin.B(Skin.Back),
            };
        }

        private static Control Glyph(MsgKind kind)
        {
            (string g, Color c) = kind switch
            {
                MsgKind.Error => ("✕", Skin.Bad),
                MsgKind.Warning => ("!", Skin.Warn),
                MsgKind.Question => ("?", Skin.Accent),
                _ => ("i", Skin.Accent),
            };
            return new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(17),
                Background = Skin.B(c),
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 0, 16, 0),
                Child = new TextBlock
                {
                    Text = g,
                    FontSize = 18,
                    FontWeight = FontWeight.Bold,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
        }

        /// <summary>Message with OK, or Yes/No (true = Yes). No is the default for questions unless defaultYes.</summary>
        public static Task<bool> Message(Window owner, string title, string text, MsgKind kind, bool yesNo = false, bool defaultYes = false)
        {
            Window w = Frame(title, 600);
            var body = new SelectableTextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = Skin.Body, Foreground = Skin.B(Skin.Text) };
            var scroll = new ScrollViewer { Content = body, MaxHeight = 520, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
            var top = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            top.Children.Add(Glyph(kind));
            Grid.SetColumn(scroll, 1);
            top.Children.Add(scroll);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            if (yesNo)
            {
                Button no = Skin.Button(L.T("No", "No"), !defaultYes);
                Button yes = Skin.Button(L.T("Si'", "Yes"), defaultYes);
                no.IsCancel = true;
                no.IsDefault = !defaultYes;
                yes.IsDefault = defaultYes;
                no.Click += (s, e) => w.Close(false);
                yes.Click += (s, e) => w.Close(true);
                buttons.Children.Add(no);
                buttons.Children.Add(yes);
                w.Opened += (s, e) => (defaultYes ? yes : no).Focus();
            }
            else
            {
                Button ok = Skin.Button("OK", true);
                ok.IsDefault = true;
                ok.IsCancel = true;
                ok.Click += (s, e) => w.Close(true);
                buttons.Children.Add(ok);
                w.Opened += (s, e) => ok.Focus();
            }
            var root = new StackPanel { Margin = new Thickness(22, 20, 22, 18) };
            root.Children.Add(top);
            root.Children.Add(buttons);
            w.Content = root;
            return Show(w, owner);
        }

        private static async Task<bool> Show(Window w, Window owner)
        {
            if (!owner.IsVisible)
            {
                var done = new TaskCompletionSource<bool>();
                w.Closed += (s, e) => done.TrySetResult(false);
                w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                w.Show();
                return await done.Task;
            }
            return await w.ShowDialog<bool>(owner);
        }

        /// <summary>Asks to type a word: true only when exactly that word was typed and Confirm pressed.</summary>
        public static async Task<bool> ConfirmWord(Window owner, string text, string word)
        {
            Window w = Frame(AppInfo.Name, 640);
            var msg = new SelectableTextBlock
            {
                Text = text + "\n\n" + L.T("Per confermare scrivi: ", "To confirm type: ") + word,
                TextWrapping = TextWrapping.Wrap,
                FontSize = Skin.Body,
                Foreground = Skin.B(Skin.Text),
            };
            TextBox box = Skin.TextBox(220);
            box.HorizontalAlignment = HorizontalAlignment.Left;
            box.Margin = new Thickness(0, 14, 0, 0);
            Button ok = Skin.Button(L.T("Conferma", "Confirm"), true);
            Button no = Skin.Button(L.T("Annulla", "Cancel"));
            ok.IsDefault = true;
            no.IsCancel = true;
            ok.Click += (s, e) => w.Close(true);
            no.Click += (s, e) => w.Close(false);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Margin = new Thickness(0, 16, 0, 0) };
            buttons.Children.Add(ok);
            buttons.Children.Add(no);
            var root = new StackPanel { Margin = new Thickness(20, 18, 20, 18) };
            root.Children.Add(msg);
            root.Children.Add(box);
            root.Children.Add(buttons);
            w.Content = root;
            w.Opened += (s, e) => box.Focus();
            bool confirmed = await Show(w, owner);
            return confirmed && (box.Text ?? "").Trim() == word;
        }

        /// <summary>Notes of a version, closed with Esc or the button.</summary>
        public static Task Notes(Window owner, string title, string text)
        {
            var w = new Window
            {
                Title = title,
                Width = 820,
                Height = 560,
                MinWidth = 420,
                MinHeight = 260,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = Skin.B(Skin.Back),
            };
            TextBox t = Skin.Output();
            t.Text = text;
            Button close = Skin.Button(L.T("Chiudi", "Close"), true);
            close.IsCancel = true;
            close.IsDefault = true;
            close.HorizontalAlignment = HorizontalAlignment.Right;
            close.Margin = new Thickness(0, 10, 0, 0);
            close.Click += (s, e) => w.Close(false);
            var dock = new DockPanel { Margin = new Thickness(16, 14, 16, 12) };
            DockPanel.SetDock(close, Dock.Bottom);
            dock.Children.Add(close);
            dock.Children.Add(t);
            w.Content = dock;
            w.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    w.Close(false);
                }
            };
            return Show(w, owner);
        }
    }
}
