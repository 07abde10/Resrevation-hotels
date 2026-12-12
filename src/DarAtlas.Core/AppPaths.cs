namespace DarAtlas.Core;

/// <summary>
/// Single place where both applications look for the database, uploaded photos, logs and the
/// local email outbox. Because the web site and the desktop back-office resolve the same folder,
/// they work on the same SQLite database without any configuration.
/// Override with the DARATLAS_DATA environment variable.
/// </summary>
public static class AppPaths
{
    public static string DataRoot { get; private set; } = Resolve();

    private static string Resolve()
    {
        var env = Environment.GetEnvironmentVariable("DARATLAS_DATA");
        if (!string.IsNullOrWhiteSpace(env)) return env;
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DarAtlas");
    }

    public static string DatabaseFile => Path.Combine(DataRoot, "daratlas.db");
    public static string ImagesDir => Path.Combine(DataRoot, "images");
    public static string LogsDir => Path.Combine(DataRoot, "logs");
    public static string OutboxDir => Path.Combine(DataRoot, "outbox");
    public static string ConnectionString => $"Data Source={DatabaseFile}";

    public static void Ensure()
    {
        foreach (var dir in new[] { DataRoot, ImagesDir, LogsDir, OutboxDir })
            Directory.CreateDirectory(dir);
    }
}
