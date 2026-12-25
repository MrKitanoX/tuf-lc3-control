using System.Security;
using System.Security.Principal;

namespace TufLc3Control;

/// <summary>
/// Inicio com o Windows como administrador, por tarefa agendada "ao fazer logon, com privilegios mais altos".
/// A chave Run nao serve para isso: ela sempre abre o app sem elevacao, e sem elevacao nao ha temperatura.
/// </summary>
public static class StartupTask
{
    const int CreateOrUpdate = 6, LogonInteractiveToken = 3;
    static string TaskName => "TufLc3Control-" + CurrentSid();

    static string CurrentSid()
    {
        using var id = WindowsIdentity.GetCurrent();
        return id.User!.Value;
    }

    static dynamic RootFolder()
    {
        var type = Type.GetTypeFromProgID("Schedule.Service", true)!;
        dynamic service = Activator.CreateInstance(type)!;
        service.Connect();
        return service.GetFolder("\\");
    }

    /// <summary>Caminho do exe aberto pela tarefa, ou null se ela nao existe.</summary>
    static string? RegisteredPath()
    {
        try { return ((string)RootFolder().GetTask(TaskName).Definition.Actions.Item(1).Path).Trim('"'); }
        catch { return null; }
    }

    public static bool Exists() => RegisteredPath() != null;

    public static bool IsEnabled() =>
        string.Equals(RegisteredPath(), StartupRegistry.ExePath, StringComparison.OrdinalIgnoreCase);

    /// <summary>Cria ou remove a tarefa, pedindo UAC se preciso. False se o usuario recusar; lanca em caso de falha.</summary>
    public static bool SetEnabled(bool enabled)
    {
        if (!enabled && !Exists()) return true;
        if (Elevation.IsAdministrator) Apply(enabled, CurrentSid());
        else
        {
            using var p = Elevation.StartSelf("--startup-task", enabled ? "on" : "off", CurrentSid());
            if (p == null) return false;
            p.WaitForExit();
        }
        if (enabled ? !IsEnabled() : Exists())
            throw new InvalidOperationException("O Agendador de Tarefas não aceitou a alteração.");
        return true;
    }

    /// <summary>Lado elevado de <see cref="SetEnabled"/> (argumento --startup-task on|off SID).</summary>
    public static int RunElevated(string[] args)
    {
        try
        {
            // valida o SID: ele vem da linha de comando e entra no nome e no XML da tarefa
            Apply(args[0] == "on", new SecurityIdentifier(args[1]).Value);
            return 0;
        }
        catch (Exception ex)
        {
            Log.Write("tarefa de inicializacao: " + ex.Message);
            return 1;
        }
    }

    static void Apply(bool enabled, string sid)
    {
        string name = "TufLc3Control-" + sid;
        if (!enabled) { RootFolder().DeleteTask(name, 0); return; }

        string xml = $"""
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo><Description>Abre o TUF LC III Control como administrador para ler a temperatura da CPU.</Description></RegistrationInfo>
              <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>{sid}</UserId></LogonTrigger></Triggers>
              <Principals><Principal id="Author"><UserId>{sid}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>5</Priority>
              </Settings>
              <Actions Context="Author"><Exec><Command>{SecurityElement.Escape(StartupRegistry.ExePath)}</Command><Arguments>--minimized</Arguments></Exec></Actions>
            </Task>
            """;
        // o usuario comum so pode ler a tarefa: se pudesse altera-la, qualquer programa ganharia administrador por ela
        string sddl = $"D:(A;;FA;;;BA)(A;;FA;;;SY)(A;;FR;;;{sid})";
        RootFolder().RegisterTask(name, xml, CreateOrUpdate, null, null, LogonInteractiveToken, sddl);
    }
}
