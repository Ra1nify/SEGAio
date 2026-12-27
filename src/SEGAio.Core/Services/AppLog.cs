namespace SEGAio.Core.Services;

/// <summary>
/// </summary>
public static class AppLog
{
    private static readonly Lock Gate = new();
    private const long MaxBytes = 4 * 1024 * 1024;

    public static void Info(string dataDir, string message) => Write(dataDir, "INFO", message);

    public static void Warn(string dataDir, string message) => Write(dataDir, "WARN", message);

    public static void Error(string dataDir, string message, Exception? ex = null) =>
        Write(dataDir, "ERROR", ex is null ? message : $"{message} | {ex}");

    private static void Write(string dataDir, string level, string message)
    {
        try
        {
            var dir = Path.Combine(dataDir, "logs");
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, "segaio.log");
            lock (Gate)
            {
                if (File.Exists(file) && new FileInfo(file).Length > MaxBytes)
                {
                    var old = Path.Combine(dir, "segaio.1.log");
                    try { File.Delete(old); } catch { }
                    File.Move(file, old);
                }
                File.AppendAllText(file,
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{level}] {message}{Environment.NewLine}");
            }
        }
        catch
        {
        }
    }
}
