using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace TrocaConta;

static class Program
{
    [STAThread]
    static void Main()
    {
        using var mutex = new Mutex(true, "TrocaConta.UnicaInstancia", out var first);
        if (!first) return;
        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApp());
    }
}

/// Estado do app + ícone da bandeja.
class TrayApp : ApplicationContext
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string AppKey = @"Software\TrocaConta";
    const string NamesKey = AppKey + @"\Nomes";

    readonly NotifyIcon tray = new() { Visible = true };
    readonly System.Windows.Forms.Timer poll = new() { Interval = 60_000 };
    readonly SemaphoreSlim gate = new(1, 1);
    readonly Panel panel;
    LoginDialog? login;

    public List<Account> Accounts { get; private set; } = [];
    /// As contas já foram lidas ao menos uma vez.
    public bool Loaded { get; private set; }
    public string? Message { get; private set; }
    public bool IsError { get; private set; }
    public bool Busy { get; private set; }
    /// Uma troca está pedida ou em andamento: novos cliques nas contas esperam.
    public bool Switching { get; private set; }

    /// Conta cuja janela do Claude Desktop está sendo aberta.
    public int? OpeningDesktop { get; private set; }

    public bool AutoSwitch
    {
        get => Registry.CurrentUser.OpenSubKey(AppKey)?.GetValue("AutoSwitch") is 1;
        set
        {
            using (var key = Registry.CurrentUser.CreateSubKey(AppKey)) key.SetValue("AutoSwitch", value ? 1 : 0);
            _ = RefreshAsync();
        }
    }

    public bool StartWithWindows
    {
        get => Registry.CurrentUser.OpenSubKey(RunKey)?.GetValue("TrocaConta") is not null;
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue("TrocaConta", $"\"{Application.ExecutablePath}\"");
            else key.DeleteValue("TrocaConta", false);
        }
    }

    public TrayApp()
    {
        panel = new Panel(this);
        tray.ContextMenuStrip = new ContextMenuStrip();
        tray.ContextMenuStrip.Opening += (_, e) => { BuildMenu(tray.ContextMenuStrip); e.Cancel = false; };
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) panel.Toggle(); };
        poll.Tick += (_, _) => _ = RefreshAsync();
        poll.Start();
        UpdateTray();
        // Só depois que o loop de mensagens começar, para voltar sempre à thread da tela.
        Application.Idle += FirstIdle;
    }

    void FirstIdle(object? sender, EventArgs e)
    {
        Application.Idle -= FirstIdle;
        _ = RefreshAsync();
        if (Environment.GetCommandLineArgs().Contains("--abrir")) panel.Toggle();
    }

    /// Uma leitura já em andamento basta; `wait` exige uma nova depois dela.
    public Task RefreshAsync(bool wait = false) => Busy && !wait ? Task.CompletedTask : RunAsync(async () =>
    {
        var before = Accounts.Find(a => a.Active);
        if (AutoSwitch) await CSwap.AutoOnceAsync();
        await ReadAccountsAsync();
        var now = Accounts.Find(a => a.Active);
        if (!Switching) SetMessage(null);
        if (before is not null && now is not null && before.Number != now.Number)
            tray.ShowBalloonTip(5000, "Conta trocada", $"Agora usando {now.Name}.", ToolTipIcon.Info);
    });

    public async Task SwitchAsync(Account account)
    {
        if (Switching) return;
        Switching = true;
        SetMessage($"Trocando para {account.Name}…");
        await RunAsync(async () =>
        {
            var result = await CSwap.SwitchAsync(account.Number);
            await ReadAccountsAsync();
            SetMessage(result.Switched ? $"Agora usando {account.Name}." : result.Message ?? "Nada mudou.");
        });
        Switching = false;
        Changed();
    }

    /// Fora da fila dos outros comandos: pode levar dezenas de segundos e não muda a conta ativa.
    public async void OpenDesktop(Account account)
    {
        if (OpeningDesktop is not null) return;
        OpeningDesktop = account.Number;
        Changed();
        try
        {
            // Notificação, porque o painel se fecha quando a janela do Desktop abre.
            if (await CSwap.OpenDesktopAsync(account) is { } note)
                tray.ShowBalloonTip(10_000, $"Claude Desktop · {account.Name}", note, ToolTipIcon.Info);
        }
        catch (Exception e)
        {
            SetMessage(e.Message, true);
            tray.ShowBalloonTip(10_000, "Não foi possível abrir o Claude Desktop", e.Message, ToolTipIcon.Error);
        }
        OpeningDesktop = null;
        Changed();
    }

    public Task SaveCurrentAsync() => RunAsync(async () =>
    {
        await CSwap.AddCurrentAsync();
        await ReadAccountsAsync();
        SetMessage("Conta salva. Agora adicione a outra.");
    });

    public void Login(Account? account)
    {
        if (login is null)
        {
            login = new LoginDialog(account);
            login.FormClosed += (_, _) => login = null;
            login.Succeeded += async () =>
            {
                await RefreshAsync(wait: true);
                panel.Open();
            };
            login.Show();
        }
        login.Activate();
    }

    public void Rename(Account account)
    {
        using var dialog = new RenameDialog(account);
        if (dialog.ShowDialog() == DialogResult.OK)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(NamesKey))
            {
                if (dialog.AccountName == "") key.DeleteValue(account.Email, false);
                else key.SetValue(account.Email, dialog.AccountName);
            }
            Accounts = WithNicknames(Accounts);
            Changed();
        }
        panel.Open();
    }

    public async void Remove(Account account)
    {
        var text = $"Remover {account.Name}?\n\nO login salvo e a janela do Claude Desktop desta conta serão apagados. "
            + (account.Active ? "O Claude Code continua logado nela." : "Para usá-la de novo, será preciso entrar outra vez.");
        if (MessageBox.Show(text, "Troca Conta", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
            await RunAsync(async () =>
            {
                await CSwap.RemoveAsync(account.Number);
                await ReadAccountsAsync();
                SetMessage($"{account.Name} foi removida.");
            });
        panel.Open(refresh: false);
    }

    async Task ReadAccountsAsync()
    {
        Accounts = WithNicknames(await CSwap.ListAsync());
        Loaded = true;
    }

    static List<Account> WithNicknames(List<Account> accounts)
    {
        using var key = Registry.CurrentUser.OpenSubKey(NamesKey);
        return [.. accounts.Select(a => a with { Nickname = key?.GetValue(a.Email) as string })];
    }

    /// Um comando por vez: uma leitura no meio de uma troca mostraria o estado antigo.
    async Task RunAsync(Func<Task> action)
    {
        Changed();
        await gate.WaitAsync();
        Busy = true;
        Changed();
        try { await action(); }
        catch (Exception e) { SetMessage(e.Message, true); }
        finally
        {
            Busy = false;
            gate.Release();
            Changed();
        }
    }

    void SetMessage(string? text, bool error = false) => (Message, IsError) = (text, error);

    void Changed()
    {
        UpdateTray();
        panel.UpdateContent();
    }

    // Menu do botão direito: também permite trocar só com o teclado.
    void BuildMenu(ContextMenuStrip menu)
    {
        menu.Items.Clear();
        foreach (var account in Accounts)
            menu.Items.Add(new ToolStripMenuItem(
                $"{account.Name}   {Percent(account.Shown?.FiveHour)} · {Percent(account.Shown?.SevenDay)}".Replace("&", "&&"),
                null, (_, _) => { if (account.NeedsLogin) Login(account); else _ = SwitchAsync(account); })
                { Checked = account.Active, Enabled = !Switching && (!account.Active || account.NeedsLogin) });
        if (Accounts.Count > 0) menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Atualizar", null, (_, _) => _ = RefreshAsync());
        menu.Items.Add("Adicionar outra conta…", null, (_, _) => Login(null));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Sair", null, (_, _) => Quit());
    }

    public static string Percent(Window? window) =>
        window?.CurrentPct is { } pct ? $"{Math.Round(pct)}%" : "—";

    void UpdateTray()
    {
        var active = Accounts.Find(a => a.Active);
        var text = active is null ? "Troca Conta"
            : $"{active.Name}\nSessão {Percent(active.Shown?.FiveHour)} · Semana {Percent(active.Shown?.SevenDay)}";
        tray.Text = text.Length > 127 ? text[..127] : text;

        var old = tray.Icon;
        tray.Icon = DrawIcon(active);
        if (old is not null) DestroyIcon(old.Handle);
    }

    /// O ícone mostra o uso da conta ativa: o maior entre sessão e semana.
    static Icon DrawIcon(Account? active)
    {
        double?[] values = [active?.Shown?.FiveHour?.CurrentPct, active?.Shown?.SevenDay?.CurrentPct];
        var pct = values.Max();
        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using var back = new SolidBrush(Panel.LevelColor(pct ?? 0));
            using var path = Panel.Round(new RectangleF(0, 0, 31, 31), 8);
            g.FillPath(back, path);
            var text = pct is { } p ? Math.Min(Math.Round(p), 100).ToString() : "–";
            using var font = new Font("Segoe UI", text.Length > 2 ? 14 : 19, FontStyle.Bold, GraphicsUnit.Pixel);
            using var center = new StringFormat(StringFormat.GenericTypographic)
                { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(text, font, Brushes.White, new RectangleF(0, 0, 32, 32), center);
        }
        return Icon.FromHandle(bitmap.GetHicon());
    }

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr handle);

    public void Quit()
    {
        poll.Stop();
        login?.Close();
        panel.Hide();
        tray.Dispose();
        ExitThread();
    }
}
