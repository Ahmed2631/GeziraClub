namespace GeziraClubDine.Services;

public sealed class AppStoragePaths
{
    public string DataRoot { get; }
    public string DatabasePath { get; }
    public string KeysPath { get; }
    public string UploadsRoot { get; }
    public string PrivateUploadsRoot { get; }
    public string PaymentProofsRoot { get; }

    public AppStoragePaths(string dataRoot)
    {
        DataRoot = Path.GetFullPath(dataRoot);
        DatabasePath = Path.Combine(DataRoot, "gezira_club_dine.db");
        KeysPath = Path.Combine(DataRoot, "keys");
        UploadsRoot = Path.Combine(DataRoot, "uploads");
        PrivateUploadsRoot = Path.Combine(DataRoot, "private-uploads");
        PaymentProofsRoot = Path.Combine(PrivateUploadsRoot, "payment-proofs");

        Directory.CreateDirectory(DataRoot);
        Directory.CreateDirectory(KeysPath);
        Directory.CreateDirectory(Path.Combine(UploadsRoot, "restaurants"));
        Directory.CreateDirectory(Path.Combine(UploadsRoot, "menus"));
        Directory.CreateDirectory(Path.Combine(UploadsRoot, "ads"));
        Directory.CreateDirectory(PaymentProofsRoot);
    }

    public static AppStoragePaths Resolve(IConfiguration config, IWebHostEnvironment env)
    {
        var configuredRoot = config["Storage:DataRoot"];
        if (!string.IsNullOrWhiteSpace(configuredRoot))
        {
            var resolved = Path.IsPathRooted(configuredRoot)
                ? configuredRoot
                : Path.GetFullPath(Path.Combine(env.ContentRootPath, configuredRoot));
            return new AppStoragePaths(resolved);
        }

        // Store all mutable runtime data OUTSIDE the project directory so dotnet watch / HotReload
        // never encounters locked SQLite (-wal/-shm) files or uploaded image file-change crashes.
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localAppData))
        {
            var candidate = Path.Combine(localAppData, "GeziraClubDine");
            if (IsDirectoryWritable(candidate))
                return new AppStoragePaths(candidate);
        }

        var tempFallback = Path.Combine(Path.GetTempPath(), "GeziraClubDine");
        if (IsDirectoryWritable(tempFallback))
            return new AppStoragePaths(tempFallback);

        return new AppStoragePaths(Path.Combine(env.ContentRootPath, "bin", "runtime-data"));
    }

    private static bool IsDirectoryWritable(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            var probe = Path.Combine(path, $".write_probe_{Guid.NewGuid():N}");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
