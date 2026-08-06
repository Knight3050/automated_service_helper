using System.IO;

namespace ScheduledOrderHelper.App.Storage;

public sealed class AppPaths
{
    public AppPaths(string rootDirectory)
    {
        RootDirectory = rootDirectory;
    }

    public string RootDirectory { get; }

    public string TaskStoreFile => Path.Combine(RootDirectory, "tasks.json");

    public string LogDirectory => Path.Combine(RootDirectory, "logs");

    public string WebView2DataDirectory => Path.Combine(RootDirectory, "WebView2");

    public static AppPaths CreateDefault()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return new AppPaths(Path.Combine(localAppData, "ScheduledOrderHelper"));
    }
}
