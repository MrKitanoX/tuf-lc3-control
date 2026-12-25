using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;

namespace TufLc3Control;

/// <summary>Privilegio de administrador: consulta e execucao do proprio exe elevado (com UAC).</summary>
public static class Elevation
{
    const int ErrorCancelled = 1223; // usuario recusou o UAC

    public static bool IsAdministrator { get; } = Check();

    static bool Check()
    {
        try
        {
            using var id = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch { return false; }
    }

    /// <summary>Inicia este exe como administrador. Null se o usuario recusar o UAC.</summary>
    public static Process? StartSelf(params string[] args)
    {
        var psi = new ProcessStartInfo(StartupRegistry.ExePath) { UseShellExecute = true, Verb = "runas" };
        foreach (var a in args) psi.ArgumentList.Add(a);
        try { return Process.Start(psi); }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled) { return null; }
    }
}
