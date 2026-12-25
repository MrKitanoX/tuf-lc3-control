using System.Drawing;

namespace TufLc3Control.UI;

/// <summary>Icone da bandeja, menu de contexto e ciclo de vida do app (a janela e opcional).</summary>
public sealed class TrayContext : ApplicationContext
{
    readonly AppSettings _settings;
    readonly DeviceHub _hub;
    readonly NotifyIcon _tray;
    readonly MainForm _form;
    readonly ToolStripMenuItem _miLcd, _miMulti;
    bool _exiting;

    public TrayContext(AppSettings settings, bool startMinimized, string? screenshotPath = null, bool startLcd = false)
    {
        _settings = settings;
        _hub = new DeviceHub(settings);
        _form = new MainForm(_hub, this);
        _ = _form.Handle; // garante handle para BeginInvoke a partir de outras threads
        Log.Write("janela montada");

        var menu = new ContextMenuStrip();
        menu.Items.Add("Abrir painel", null, (_, _) => ShowForm());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Reaplicar efeito das fans", null, (_, _) => RunBackground(() => _hub.ApplyFans(false)));
        _miMulti = new ToolStripMenuItem("Iniciar efeito multicor", null, (_, _) => ToggleMulti());
        menu.Items.Add(_miMulti);
        _miLcd = new ToolStripMenuItem("Exibir no LCD", null, (_, _) => ToggleLcd());
        menu.Items.Add(_miLcd);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Sair", null, (_, _) => ExitApp());

        _tray = new NotifyIcon
        {
            Icon = IconFactory.CreateTrayIcon(AppSettings.ParseColor(settings.FanColor, Color.OrangeRed)),
            Text = "TUF LC III Control",
            Visible = true,
            ContextMenuStrip = menu,
        };
        _tray.DoubleClick += (_, _) => ShowForm();
        menu.Opening += (_, _) =>
        {
            _miLcd.Text = _hub.Player.IsRunning ? "Parar exibição no LCD" : "Exibir no LCD";
            _miMulti.Text = _hub.FanPlayer.IsRunning ? "Parar efeito multicor" : "Iniciar efeito multicor";
        };

        _hub.Changed += () => { try { _form.BeginInvoke(UpdateTooltip); } catch { } };
        SingleInstance.Listen(
            () => { try { _form.BeginInvoke(ShowForm); } catch { } },
            () => { try { _form.BeginInvoke(ExitApp); } catch { } });

        if (!startMinimized) ShowForm();
        if (screenshotPath != null) _form.ScheduleScreenshots(screenshotPath, ExitApp);

        RunBackground(() =>
        {
            // o instalador pode recriar a chave Run numa atualizacao; com a tarefa agendada ela sobra
            if (StartupTask.IsEnabled()) StartupRegistry.SetEnabled(false);
            _hub.ConnectMissing();
            // so o modo de fans escolhido age ao abrir: efeito do controlador ou multicor
            if (_settings.FanUseMulti == true) { if (_settings.MultiAutoStart) _hub.StartMultiFans(); }
            else if (_settings.FansAutoApply) _hub.ApplyFans(false);
            if (_settings.LcdAutoStart || startLcd) _hub.StartLcd();
        });
    }

    static void RunBackground(Action a) => ThreadPool.QueueUserWorkItem(_ => { try { a(); } catch { } });

    void UpdateTooltip()
    {
        string aura = _hub.Aura != null ? "Aura OK" : "Aura ausente";
        string lcd = _hub.Lcd != null ? (_hub.Player.IsRunning ? "LCD: " + _hub.Player.Status : "LCD OK") : "LCD ausente";
        string text = $"TUF LC III Control\n{aura} · {lcd}";
        _tray.Text = text.Length > 63 ? text[..63] : text;
    }

    void ToggleMulti()
    {
        if (_hub.FanPlayer.IsRunning) RunBackground(_hub.StopMultiFans);
        else RunBackground(() =>
        {
            var err = _hub.StartMultiFans();
            if (err != null) _form.BeginInvoke(() => _tray.ShowBalloonTip(3000, "Fans", err, ToolTipIcon.Warning));
        });
    }

    void ToggleLcd()
    {
        if (_hub.Player.IsRunning) _hub.StopLcd();
        else RunBackground(() =>
        {
            var err = _hub.StartLcd();
            if (err != null) _form.BeginInvoke(() => _tray.ShowBalloonTip(3000, "LCD", err, ToolTipIcon.Warning));
        });
    }

    public void ShowForm()
    {
        _form.Show();
        if (_form.WindowState == FormWindowState.Minimized) _form.WindowState = FormWindowState.Normal;
        _form.Activate();
    }

    public void UpdateTrayColor(Color c)
    {
        var old = _tray.Icon;
        _tray.Icon = IconFactory.CreateTrayIcon(c);
        old?.Dispose();
    }

    /// <summary>Troca esta instancia por uma elevada. Se o usuario recusar o UAC, nada muda.</summary>
    public void RestartElevated()
    {
        var args = new List<string> { "--show", "--restarted" };
        if (_hub.Player.IsRunning) args.Add("--start-lcd");
        if (Log.Enabled) args.Add("--log");
        if (AppSettings.OverridePath != null) args.AddRange(new[] { "--settings", Path.GetFullPath(AppSettings.OverridePath) });
        using var p = Elevation.StartSelf(args.ToArray());
        if (p != null) ExitApp();
    }

    public void ExitApp()
    {
        if (_exiting) return;
        _exiting = true;
        _tray.Visible = false;
        _hub.Dispose();
        _form.AllowClose = true;
        _form.Close();
        ExitThread();
    }
}
