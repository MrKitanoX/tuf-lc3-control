using System.Security.AccessControl;
using System.Security.Principal;

namespace TufLc3Control;

/// <summary>
/// Instancia unica (mutex) e eventos nomeados para uma segunda execucao pedir que a primeira mostre a janela
/// ou feche. Os objetos dao acesso explicito ao usuario: criados pelo app elevado com a permissao padrao,
/// uma segunda execucao sem elevacao receberia "acesso negado".
/// </summary>
public static class SingleInstance
{
    const string MutexName = @"Local\TufLc3Control-single-instance";
    const string ShowEventName = @"Local\TufLc3Control-show";
    const string QuitEventName = @"Local\TufLc3Control-quit";

    static SecurityIdentifier User()
    {
        using var id = WindowsIdentity.GetCurrent();
        return id.User!;
    }

    /// <summary>Vira a instancia unica, esperando a anterior sair por ate waitMs. Null se ja existe outra.</summary>
    public static Mutex? Acquire(int waitMs)
    {
        var sec = new MutexSecurity();
        sec.AddAccessRule(new MutexAccessRule(User(), MutexRights.FullControl, AccessControlType.Allow));
        Mutex mutex;
        try { mutex = MutexAcl.Create(false, MutexName, out _, sec); }
        catch (UnauthorizedAccessException) { return null; }
        try { if (mutex.WaitOne(waitMs)) return mutex; }
        catch (AbandonedMutexException) { return mutex; } // a anterior terminou sem liberar: agora e nosso
        mutex.Dispose();
        return null;
    }

    public static void SignalShow() => Signal(ShowEventName);

    /// <summary>Pede para a instancia aberta (mesmo elevada) sair e espera ate 5 s.</summary>
    public static void SignalQuit()
    {
        if (!Signal(QuitEventName)) return;
        Acquire(5000)?.Dispose();
    }

    static bool Signal(string name)
    {
        try
        {
            using var ev = EventWaitHandle.OpenExisting(name);
            return ev.Set();
        }
        catch { return false; }
    }

    public static void Listen(Action onShow, Action onQuit)
    {
        var sec = new EventWaitHandleSecurity();
        sec.AddAccessRule(new EventWaitHandleAccessRule(User(), EventWaitHandleRights.FullControl, AccessControlType.Allow));
        var events = new WaitHandle[]
        {
            EventWaitHandleAcl.Create(false, EventResetMode.AutoReset, ShowEventName, out _, sec),
            EventWaitHandleAcl.Create(false, EventResetMode.AutoReset, QuitEventName, out _, sec),
        };
        new Thread(() =>
        {
            while (true) (WaitHandle.WaitAny(events) == 0 ? onShow : onQuit)();
        }) { IsBackground = true, Name = "SingleInstance" }.Start();
    }
}
