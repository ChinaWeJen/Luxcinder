using Avalonia;
using System;
using System.Diagnostics;
using System.IO;

namespace Luxcinder.Editor;

sealed class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            try
            {
                string log = Path.Combine(Path.GetTempPath(), "Luxcinder.Editor.crash.log");
                File.WriteAllText(log, ex.ToString());
                Debug.WriteLine(ex);
            }
            catch
            {
                // ignored
            }

            throw;
        }
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}

