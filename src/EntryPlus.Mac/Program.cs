using System;
using System.Threading;
using Avalonia;
using EntryPlus.Core;

namespace EntryPlus
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Mutex? single = null;
            try
            {
                single = new Mutex(true, "Entry-Plus-DeathWalkeR", out bool first);
                if (!first)
                {
                    Console.Error.WriteLine(AppInfo.Name + " is already open.");
                    return 0;
                }
            }
            catch (Exception)
            {
                // named mutexes unavailable: macOS keeps one instance of an .app anyway
            }
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Write("ERRORE imprevisto: " + e.ExceptionObject);
            try
            {
                return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
            }
            finally
            {
                single?.Dispose();
            }
        }

        public static AppBuilder BuildAvaloniaApp()
        {
            return AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
        }
    }
}
