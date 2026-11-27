namespace TufLc3Control;

/// <summary>Log opcional em %APPDATA%\TufLc3Control\log.txt (ativado com --log). Util para relatar problemas.</summary>
public static class Log
{
    static readonly object Lock = new();
    public static bool Enabled { get; set; }
    public static string Path => System.IO.Path.Combine(AppSettings.Directory, "log.txt");

    public static void Write(string message)
    {
        if (!Enabled) return;
        try
        {
            lock (Lock)
            {
                Directory.CreateDirectory(AppSettings.Directory);
                File.AppendAllText(Path, $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}");
            }
        }
        catch { }
    }
}
