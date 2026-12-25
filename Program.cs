using TufLc3Control.UI;

namespace TufLc3Control;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--diag")
            return Diagnostics.Run(args.Skip(1).ToArray());

        if (args.Length == 3 && args[0] == "--startup-task") return StartupTask.RunElevated(args[1..]);
        if (args.Contains("--quit")) { SingleInstance.SignalQuit(); return 0; }
        if (args.Contains("--uninstall"))
        {
            SingleInstance.SignalQuit();
            try { StartupTask.SetEnabled(false); return 0; } catch { return 1; }
        }

        // --restarted: aberto por outra instancia que esta saindo (reabrir como administrador)
        using var mutex = SingleInstance.Acquire(args.Contains("--restarted") ? 15000 : 0);
        if (mutex == null)
        {
            // Ja existe uma instancia: pede para ela mostrar a janela (menos no inicio automatico com o Windows).
            if (!args.Contains("--minimized")) SingleInstance.SignalShow();
            return 0;
        }

        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "--settings") AppSettings.OverridePath = args[i + 1];
        Log.Enabled = args.Contains("--log");
        Log.Write("inicio v" + typeof(Program).Assembly.GetName().Version);
        ApplicationConfiguration.Initialize();
        var settings = AppSettings.Load();
        bool minimized = settings.StartMinimized || args.Contains("--minimized");
        if (args.Contains("--show")) minimized = false;
        string? shot = null;
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "--screenshot") shot = args[i + 1];
        AppDomain.CurrentDomain.UnhandledException += (_, e) => WriteCrash(e.ExceptionObject);
        Application.ThreadException += (_, e) => WriteCrash(e.Exception);
        try { Application.Run(new TrayContext(settings, minimized && shot == null, shot, args.Contains("--start-lcd"))); }
        catch (Exception ex) { WriteCrash(ex); throw; }
        return 0;
    }

    static void WriteCrash(object ex)
    {
        try
        {
            Directory.CreateDirectory(AppSettings.Directory);
            File.AppendAllText(Path.Combine(AppSettings.Directory, "crash.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch { }
    }
}
