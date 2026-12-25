using Microsoft.Win32;

namespace TufLc3Control;

/// <summary>Inicio com o Windows pela chave Run do usuario atual, sem elevacao (ver <see cref="StartupTask"/>).</summary>
public static class StartupRegistry
{
    const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "TufLc3Control";

    public static string ExePath => Environment.ProcessPath ?? Application.ExecutablePath;

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath, false);
        var v = key?.GetValue(ValueName) as string;
        return !string.IsNullOrEmpty(v) && v.Contains(ExePath, StringComparison.OrdinalIgnoreCase);
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(KeyPath, true);
        if (key == null) return;
        if (enabled) key.SetValue(ValueName, $"\"{ExePath}\" --minimized");
        else key.DeleteValue(ValueName, false);
    }
}
