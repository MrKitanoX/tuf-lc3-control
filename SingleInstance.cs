namespace TufLc3Control;

/// <summary>Evento nomeado para a segunda instancia pedir que a primeira mostre a janela.</summary>
public static class SingleInstance
{
    const string EventName = @"Local\TufLc3Control-show";

    public static void SignalShow()
    {
        try
        {
            using var ev = EventWaitHandle.OpenExisting(EventName);
            ev.Set();
        }
        catch { }
    }

    public static Thread Listen(Action onShow)
    {
        var ev = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
        var t = new Thread(() =>
        {
            while (true)
            {
                ev.WaitOne();
                onShow();
            }
        }) { IsBackground = true, Name = "SingleInstance" };
        t.Start();
        return t;
    }
}
