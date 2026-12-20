using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using EntryPlus.Core;
using EntryPlus.UI;

namespace EntryPlus
{
    public sealed class App : Application
    {
        public override void Initialize()
        {
            Name = AppInfo.Name;
            RequestedThemeVariant = ThemeVariant.Dark;
            var fluent = new FluentTheme();
            fluent.Palettes[ThemeVariant.Dark] = new ColorPaletteResources
            {
                Accent = Skin.Accent,
                RegionColor = Skin.Back,
                AltHigh = Skin.Back,
                ChromeMediumLow = Skin.Panel,
                ChromeMedium = Skin.Field,
                BaseHigh = Skin.Text,
            };
            Styles.Add(fluent);
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.MainWindow = new MainWindow();
            }
            base.OnFrameworkInitializationCompleted();
        }
    }
}
