using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ClaudeSwitch;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args is ["--demo", ..])
        {
            ApplicationConfiguration.Initialize();
            Demo.Run(args.ElementAtOrDefault(1));
            return;
        }
        using var mutex = new Mutex(true, "ClaudeSwitch.UnicaInstancia", out var first);
        if (!first) return;
        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApp());
    }
}

/// Estado do app + ícone da bandeja.
class TrayApp : ApplicationContext, IPanelHost
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string AppKey = @"Software\ClaudeSwitch";
    const string DesktopNormalValue = "DesktopNormal";

    readonly string appKey;
    readonly string namesKey;
    readonly NotifyIcon tray = new();
    readonly System.Windows.Forms.Timer poll = new() { Interval = 60_000 };
    readonly SemaphoreSlim gate = new(1, 1);
    readonly Panel panel;
    bool? autoSwitch;
    bool? startWithWindows;
    string? iconKey;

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
        get => autoSwitch ??= ReadAutoSwitch();
        set
        {
            autoSwitch = value;
            using (var key = Registry.CurrentUser.CreateSubKey(appKey)) key.SetValue("AutoSwitch", value ? 1 : 0);
            _ = RefreshAsync();
        }
    }

    public bool StartWithWindows
    {
        get => startWithWindows ??= ReadStartWithWindows();
        set
        {
            startWithWindows = value;
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue("ClaudeSwitch", $"\"{Application.ExecutablePath}\"");
            else key.DeleteValue("ClaudeSwitch", false);
        }
    }

    // O painel lê as duas opções a cada desenho; o registro só é consultado uma vez.
    bool ReadAutoSwitch()
    {
        using var key = Registry.CurrentUser.OpenSubKey(appKey);
        return key?.GetValue("AutoSwitch") is 1;
    }

    bool ReadStartWithWindows()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue("ClaudeSwitch") is not null;
    }

    /// `pt`, `en` ou `auto`; o instalador grava o mesmo valor.
    internal string LanguageChoice
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(appKey);
            return key?.GetValue(Language.ValueName) as string ?? Language.Auto;
        }
        set
        {
            using (var key = Registry.CurrentUser.CreateSubKey(appKey)) key.SetValue(Language.ValueName, value);
            Language.Apply(value);
            // A mensagem na tela ficou no idioma anterior.
            SetMessage(null);
            UpdateTray();
            panel.RefreshScreen();
        }
    }

    public bool DesktopLauncherExists() => Desktop.Detect() != DesktopLauncher.None;

    /// O programa de teste troca para conferir as notificações sem a bandeja real.
    internal Action<string, string, ToolTipIcon>? BalloonAction { get; set; }

    void Notify(string title, string text, ToolTipIcon icon, int timeout = 10_000)
    {
        if (BalloonAction is { } balloon) balloon(title, text, icon);
        else tray.ShowBalloonTip(timeout, title, text, icon);
    }

    public TrayApp() : this(AppKey, trayVisible: true) { }

    public TrayApp(string appKey, bool trayVisible)
    {
        this.appKey = appKey;
        namesKey = appKey + @"\Nomes";
        Language.Apply(LanguageChoice);
        tray.Visible = trayVisible;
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
        string? autoError = null;
        if (AutoSwitch)
        {
            try { await CSwap.AutoOnceAsync(); }
            catch (CSwapException e) { autoError = e.Message; }
        }
        try { await ReadAccountsAsync(); }
        catch (CSwapException) when (Switching) { return; }
        var now = Accounts.Find(a => a.Active);
        if (!Switching) SetMessage(autoError, autoError is not null);
        if (before is not null && now is not null && before.Number != now.Number)
            Notify(Strings.AccountSwitched, string.Format(Strings.NowUsing, now.Name), ToolTipIcon.Info, 5000);
    });

    public async Task SwitchAsync(Account account)
    {
        if (Switching) return;
        Switching = true;
        SetMessage(string.Format(Strings.SwitchingTo, account.Name));
        await RunAsync(async () =>
        {
            var result = await CSwap.SwitchAsync(account.Number);
            await ReadAccountsAsync();
            var reread = Accounts.Find(a => a.Number == account.Number);
            if (result.Switched) SetMessage(string.Format(Strings.NowUsing, account.Name));
            else if (account.ForeignCredential)
            {
                if (reread is not null && !reread.ForeignCredential) SetMessage(string.Format(Strings.LoginRestored, account.Name));
                else SetMessage(Strings.RestoreFailed, true);
            }
            else SetMessage(result.Message ?? Strings.NothingChanged);
        });
        Switching = false;
        Changed();
    }

    /// Primeiro clique em "Abrir no Desktop": com conta marcada ou pasta já usada abre direto;
    /// na primeira vez pergunta se a conta é a do Desktop normal.
    public void OpenDesktop(Account account)
    {
        if (OpeningDesktop is not null || account.UsageStatus == "api_key") return;
        if (Desktop.Detect() != DesktopLauncher.None && !HasMarkedDesktop() && Desktop.IsFirstUse(account))
        {
            panel.ShowDesktopChoice(account);
            return;
        }
        _ = OpenDesktopStartAsync(account, IsDesktopNormal(account));
    }

    /// "Sim, abrir o normal" marca a conta; "Não, janela separada" não grava nada.
    public void OpenDesktopChoice(Account account, bool normal)
    {
        if (normal) SetDesktopNormal(account, true);
        _ = OpenDesktopStartAsync(account, normal);
    }

    /// Fora da fila dos outros comandos: pode levar dezenas de segundos e não muda a conta ativa.
    internal async Task OpenDesktopStartAsync(Account account, bool normal)
    {
        if (OpeningDesktop is not null) return;
        OpeningDesktop = account.Number;
        Changed();
        try
        {
            string? note = null;
            if (normal) await Desktop.OpenNormalAsync();
            else note = await Desktop.OpenSeparateAsync(account);
            // Notificação, porque o painel se fecha quando a janela do Desktop abre.
            if (note is not null) Notify($"Claude Desktop · {account.Name}", note, ToolTipIcon.Info);
        }
        catch (Exception e)
        {
            SetMessage(e.Message, true);
            Notify(Strings.DesktopOpenFailed, e.Message, ToolTipIcon.Error);
        }
        finally
        {
            OpeningDesktop = null;
            Changed();
        }
    }

    public bool IsDesktopNormal(Account account) => ReadDesktopNormal() == AccountKey(account);

    public void SetDesktopNormal(Account account, bool normal)
    {
        using var key = Registry.CurrentUser.CreateSubKey(appKey);
        if (normal) key.SetValue(DesktopNormalValue, AccountKey(account));
        else key.DeleteValue(DesktopNormalValue, false);
    }

    bool HasMarkedDesktop() =>
        ReadDesktopNormal() is { Length: > 0 } marked && Accounts.Any(a => AccountKey(a) == marked);

    string? ReadDesktopNormal()
    {
        using var key = Registry.CurrentUser.OpenSubKey(appKey);
        return key?.GetValue(DesktopNormalValue) as string;
    }

    public Task SaveCurrentAsync() => RunAsync(async () =>
    {
        await CSwap.AddCurrentAsync();
        await ReadAccountsAsync();
        SetMessage(Strings.AccountSaved);
    });

    public void Login(Account? account) => panel.ShowLogin(account);

    public void Rename(Account account) => panel.ShowRename(account);

    /// Salva o apelido pela chave e-mail + uuid, para não misturar contas do mesmo e-mail.
    public void SaveNickname(Account account, string name) => SetNickname(account, name);

    public Task CompleteLoginAsync(bool added) => RunAsync(async () =>
    {
        await ReadAccountsAsync();
        SetMessage(added ? Strings.AccountAdded : Strings.LoginRenewed);
    });

    /// Salva o apelido pela chave e-mail + uuid, para não misturar contas do mesmo e-mail.
    internal void SetNickname(Account account, string name)
    {
        using (var key = Registry.CurrentUser.CreateSubKey(namesKey))
        {
            var valueName = AccountKey(account);
            if (name == "") key.DeleteValue(valueName, false);
            else key.SetValue(valueName, name);
        }
        Accounts = WithNicknames(Accounts, namesKey);
        Changed();
    }

    public void Remove(Account account) => panel.ShowRemove(account);

    public Task RemoveAccountAsync(Account account) => RunAsync(async () =>
    {
        await CSwap.RemoveAsync(account.Number);
        if (IsDesktopNormal(account)) SetDesktopNormal(account, false);
        await ReadAccountsAsync();
        SetMessage(string.Format(Strings.AccountRemoved, account.Name));
    });

    async Task ReadAccountsAsync()
    {
        Accounts = WithNicknames(await CSwap.ListAsync(), namesKey);
        Loaded = true;
    }

    static string AccountKey(Account account) => $"{account.Email}|{account.OrganizationUuid ?? ""}";

    internal static List<Account> WithNicknames(List<Account> accounts, string namesKey)
    {
        // writable só para a migração do valor antigo (nome = e-mail).
        using var key = Registry.CurrentUser.OpenSubKey(namesKey, writable: true);
        if (key is not null) MigrateNicknames(key, accounts);
        return [.. accounts.Select(a => a with { Nickname = key?.GetValue(AccountKey(a)) as string })];
    }

    static void MigrateNicknames(RegistryKey key, List<Account> accounts)
    {
        // D4: o apelido antigo (nome = e-mail) passa para cada conta atual daquele e-mail.
        foreach (var group in accounts.GroupBy(a => a.Email))
        {
            if (key.GetValue(group.Key) is not string oldNickname) continue;
            foreach (var account in group)
            {
                var valueName = AccountKey(account);
                // O valor novo já existente vence o antigo.
                if (key.GetValue(valueName) is null) key.SetValue(valueName, oldNickname);
            }
            // Só depois de copiar para todas as contas daquele e-mail.
            key.DeleteValue(group.Key, false);
        }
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
                { Checked = account.Active, Enabled = !Switching && (!account.Active || account.NeedsLogin || account.ForeignCredential) });
        if (Accounts.Count > 0) menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Strings.Refresh, null, (_, _) => _ = RefreshAsync());
        menu.Items.Add(Strings.AddAnotherAccount, null, (_, _) => Login(null));
        menu.Items.Add(LanguageMenu());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Strings.Quit, null, (_, _) => Quit());
    }

    // O título fica nos dois idiomas, para quem caiu no idioma errado conseguir achar.
    ToolStripMenuItem LanguageMenu()
    {
        var choice = LanguageChoice;
        var menu = new ToolStripMenuItem("Idioma / Language");
        foreach (var (value, text) in new[]
            { (Language.Auto, Strings.LanguageAuto), (Language.Portuguese, "Português"), (Language.English, "English") })
            menu.DropDownItems.Add(new ToolStripMenuItem(text, null, (_, _) => LanguageChoice = value) { Checked = choice == value });
        return menu;
    }

    public static string Percent(Window? window) =>
        window?.CurrentPct is { } pct ? $"{Math.Round(pct)}%" : "—";

    void UpdateTray()
    {
        var active = Accounts.Find(a => a.Active);
        var text = active is null ? "Claude Switch"
            : $"{active.Name}\n{string.Format(Strings.TrayUsage, Percent(active.Shown?.FiveHour), Percent(active.Shown?.SevenDay))}";
        text = text.Length > 127 ? text[..127] : text;
        if (tray.Text != text) tray.Text = text;

        // O ícone só é refeito quando o número ou a cor que ele mostra mudam.
        var key = IconKey(active);
        if (key == iconKey) return;
        iconKey = key;
        var old = tray.Icon;
        tray.Icon = DrawIcon(active);
        if (old is not null) DestroyIcon(old.Handle);
    }

    static string IconKey(Account? active)
    {
        double?[] values = [active?.Shown?.FiveHour?.CurrentPct, active?.Shown?.SevenDay?.CurrentPct];
        var pct = values.Max();
        var value = pct is { } p ? Math.Min(Math.Round(p, 1), 100).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) : "–";
        return value;
    }

    /// O ícone mostra o uso da conta ativa: o maior entre sessão e semana.
    static Icon DrawIcon(Account? active)
    {
        double?[] values = [active?.Shown?.FiveHour?.CurrentPct, active?.Shown?.SevenDay?.CurrentPct];
        var pct = values.Max();
        var size = SystemInformation.SmallIconSize;
        var width = Math.Max(1, size.Width);
        var height = Math.Max(1, size.Height);
        using var bitmap = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Transparent);
            DrawAppIcon(g, width, height, pct);
        }
        return Icon.FromHandle(bitmap.GetHicon());
    }

    /// Ícone A: quadrado terracota, `>_` branco e barra de uso na base (amarelo a partir de 90%).
    public static void DrawAppIcon(Graphics g, int width, int height, double? pct)
    {
        var size = (float)Math.Min(width, height);
        if (size <= 0) return;
        var baseSize = size <= 16 ? 16f : size <= 20 ? 20f : size <= 24 ? 24f : 32f;
        var k = size / baseSize;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var square = new RectangleF(0, 0, size, size);
        using var shape = Panel.Round(square, RadiusOf(baseSize) * k);
        using (var back = new SolidBrush(Panel.Accent))
            g.FillPath(back, shape);
        var state = g.Save();
        g.SetClip(shape, CombineMode.Intersect);
        var barHeight = BarOf(baseSize) * k;
        using (var barBack = new SolidBrush(Color.FromArgb(0x8E, 0x45, 0x2E)))
            g.FillRectangle(barBack, 0, size - barHeight, size, barHeight);
        if (pct is { } usage && usage > 0)
        {
            var fill = Math.Clamp(usage / 100.0, 0, 1) * size;
            using var bar = new SolidBrush(usage >= 90 ? Color.FromArgb(0xFF, 0xE0, 0x8A) : Color.White);
            g.FillRectangle(bar, 0, size - barHeight, (float)fill, barHeight);
        }
        g.Restore(state);

        var p = SymbolOf(baseSize, k);
        using var pen = new Pen(Color.White, p.Pen) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        using (var chevron = new GraphicsPath())
        {
            // `>` com vértice no meio e as duas pontas alinhadas.
            var mid = (p.Top + p.Bottom) / 2;
            chevron.AddLines([new PointF(p.Left, p.Top), new PointF(p.Right, mid), new PointF(p.Left, p.Bottom)]);
            g.DrawPath(pen, chevron);
        }
        g.DrawLine(pen, p.UnderLeft, p.Bottom, p.UnderRight, p.Bottom);
    }

    static float RadiusOf(float baseSize) => baseSize switch { 16 => 4, 20 => 5, 24 => 6, _ => 8 };
    static float BarOf(float baseSize) => baseSize switch { 16 => 3, 20 => 4, 24 => 4.5f, _ => 6 };

    readonly record struct Symbol(
        float Pen, float Left, float Right, float Top, float Bottom, float UnderLeft, float UnderRight);

    static Symbol SymbolOf(float baseSize, float k) => baseSize switch
    {
        16 => new Symbol(1.6f * k, 4.6f * k, 8.1f * k, 3.9f * k, 10.2f * k, 8.6f * k, 11.7f * k),
        20 => new Symbol(2f * k, 5.6f * k, 10.1f * k, 4.9f * k, 12.8f * k, 10.7f * k, 14.6f * k),
        24 => new Symbol(2.4f * k, 6.6f * k, 12f * k, 6f * k, 15.6f * k, 12.7f * k, 17.5f * k),
        _ => new Symbol(3f * k, 8.8f * k, 16f * k, 8f * k, 20.8f * k, 17f * k, 23.2f * k),
    };

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr handle);

    public void Quit()
    {
        poll.Stop();
        panel.Shutdown();
        tray.Dispose();
        // O programa de teste não roda Application.Run; só encerra o laço quando ele existe.
        if (Application.MessageLoop) ExitThread();
    }
}
