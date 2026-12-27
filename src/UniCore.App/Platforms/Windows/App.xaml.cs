using Microsoft.UI.Xaml;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace UniCore.App.WinUI;

/// <summary>
/// Provides application-specific behavior to supplement the default Application class.
/// </summary>
public partial class App : MauiWinUIApplication
{

    private static System.Threading.Mutex? _instanceMutex;

    private static void EnsureSingleInstance()
    {
        _instanceMutex = new System.Threading.Mutex(
            true,
            @"Local\UniCore.Desktop.Session.v1",
            out var isFirstInstance);

        if (!isFirstInstance)
        {
            _instanceMutex.Dispose();
            _instanceMutex = null;

            System.Environment.Exit(0);
        }
    }

	/// <summary>
	/// Initializes the singleton application object.  This is the first line of authored code
	/// executed, and as such is the logical equivalent of main() or WinMain().
	/// </summary>
	public App()
	{
        System.AppDomain.CurrentDomain.UnhandledException += (_, e) =>
{
    WriteStartupLog(e.ExceptionObject?.ToString() ?? "Unknown exception");
};

this.UnhandledException += (_, e) =>
{
    WriteStartupLog(e.Exception?.ToString() ?? e.Message);
};

EnsureSingleInstance();
		this.InitializeComponent();
	}

	private static void WriteStartupLog(string message)
{
    try
    {
        var folder = System.IO.Path.Combine(
            System.Environment.GetFolderPath(
                System.Environment.SpecialFolder.LocalApplicationData),
            "UniCore", "Diagnostics");

        System.IO.Directory.CreateDirectory(folder);

        System.IO.File.AppendAllText(
            System.IO.Path.Combine(folder, "startup.log"),
            System.DateTime.Now.ToString("O") +
            System.Environment.NewLine +
            message +
            System.Environment.NewLine);
    }
    catch { }
}

protected override MauiApp CreateMauiApp()
{
    try
    {
        WriteStartupLog("Creating MauiApp");
        if (System.Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") is not null &&
    System.Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") is not null)
{
    System.Environment.SetEnvironmentVariable(
        "ASPNETCORE_ENVIRONMENT",
        null,
        System.EnvironmentVariableTarget.Process);
}

var app = MauiProgram.CreateMauiApp();
        WriteStartupLog("MauiApp created successfully");
        return app;
    }
    catch (System.Exception ex)
    {
        WriteStartupLog(ex.ToString());
        throw;
    }
}
}

