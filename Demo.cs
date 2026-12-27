using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace ClaudeSwitch;

/// `ClaudeSwitch.exe --demo` abre o painel com contas fictícias, sem usar o `cswap` nem gravar nada.
/// `ClaudeSwitch.exe --demo <pasta>` grava ali as imagens do README, nos dois idiomas, e termina.
sealed class Demo : ApplicationContext, IPanelHost
{
    const float PrintScale = 2;

    readonly Panel panel;

    public List<Account> Accounts { get; private set; } = [];
    public bool Loaded => true;
    public string? Message => null;
    public bool IsError => false;
    public bool Busy => false;
    public bool Switching => false;
    public int? OpeningDesktop => null;
    public bool AutoSwitch { get; set; }
    public bool StartWithWindows { get; set; }

    Demo(Rectangle? area, float scale)
    {
        // O login de exemplo só escreve um link e espera o código.
        CSwap.ExecutablePath = "demo";
        CSwap.StartProcess = static info =>
        {
            info.FileName = "cmd.exe";
            info.ArgumentList.Clear();
            info.Arguments = "/d /c \"echo https://example.com/oauth/authorize & set /p code=\"";
            return Process.Start(info)!;
        };
        PrivateBrowser.OpenAction = static _ => true;
        panel = new Panel(this, area, scale);
    }

    public static void Run(string? folder)
    {
        if (folder is not null) { WriteImages(folder); return; }
        Language.Apply(null);
        var demo = new Demo(null, 0) { Accounts = TwoAccounts() };
        // Aqui não há ícone na bandeja: fechar o painel encerra a demonstração.
        demo.panel.VisibleChanged += (_, _) => { if (!demo.panel.Visible) demo.Quit(); };
        demo.panel.Open(refresh: false);
        Application.Run(demo);
    }

    static void WriteImages(string folder)
    {
        Panel.AnimationsEnabled = static () => false;
        foreach (var language in new[] { Language.Portuguese, Language.English })
        {
            Language.Apply(language);
            var target = Directory.CreateDirectory(Path.Combine(folder, language)).FullName;
            // Longe da tela, para o mouse não realçar nenhum botão.
            using var demo = new Demo(new Rectangle(-5000, 0, 2000, 3000), PrintScale);
            demo.Print(target, "panel-light", TwoAccounts(), dark: false);
            demo.Print(target, "panel-dark", TwoAccounts(), dark: true);
            demo.Print(target, "first-run", [], dark: false);
            demo.Print(target, "login-expired", ExpiredAccount(), dark: false);
            demo.Print(target, "add-account", TwoAccounts(), dark: false, login: true);
            demo.panel.Dispose();
        }
    }

    void Print(string folder, string name, List<Account> accounts, bool dark, bool login = false)
    {
        Accounts = accounts;
        Panel.DarkOverride = dark;
        panel.Open(refresh: false);
        if (login)
        {
            panel.ShowLogin(null);
            var limit = Stopwatch.StartNew();
            while (panel.ActiveScreen is not LoginScreen { HasNativeFocus: true })
            {
                if (limit.Elapsed > TimeSpan.FromSeconds(20)) throw new TimeoutException("O login de exemplo não ficou pronto.");
                Application.DoEvents();
                Thread.Sleep(20);
            }
        }
        Application.DoEvents();
        using var drawn = panel.Snapshot();
        // Cantos transparentes, como o Windows 11 mostra o painel.
        using var image = new Bitmap(drawn.Width, drawn.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(image))
        using (var brush = new TextureBrush(drawn))
        using (var shape = Panel.Round(new RectangleF(0, 0, drawn.Width, drawn.Height), 10 * PrintScale))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.FillPath(brush, shape);
        }
        image.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
        panel.Hide();
    }

    static List<Account> TwoAccounts() =>
    [
        Sample(1, "ana@example.com", Strings.DemoWork, "Max", active: true, 20, 40, scoped: 10),
        Sample(2, "bruno@example.com", "Bruno", "Pro", active: false, 80, 35),
    ];

    static List<Account> ExpiredAccount() =>
    [
        Sample(1, "ana@example.com", Strings.DemoWork, "Max", active: true, 20, 40),
        new(2, "bruno@example.com", false, "relogin_required", null, null, null, new Plan("Pro"), null) { Nickname = "Bruno" },
    ];

    static Account Sample(int number, string email, string name, string plan, bool active,
        double session, double week, double? scoped = null)
    {
        // Meio minuto de folga: o texto não muda enquanto a imagem é feita.
        var now = DateTimeOffset.Now.AddSeconds(30);
        var weekReset = now.AddDays(3).AddHours(4);
        return new Account(number, email, active, "ok",
            new Usage(new Window(session, now.AddHours(2).AddMinutes(11), null), new Window(week, weekReset, null),
                scoped is { } pct ? [new Window(pct, weekReset, "Opus")] : null),
            null, null, new Plan(plan), null) { Nickname = name };
    }

    void Update(Func<Account, Account> change)
    {
        Accounts = [.. Accounts.Select(change)];
        panel.UpdateContent();
    }

    public bool DesktopLauncherExists() => true;
    public bool IsDesktopNormal(Account account) => account.Number == 1;
    public void SetDesktopNormal(Account account, bool normal) { }
    public Task RefreshAsync(bool wait = false) => Task.CompletedTask;
    public Task SaveCurrentAsync() => Task.CompletedTask;
    public Task CompleteLoginAsync(bool added) => Task.CompletedTask;
    public void Login(Account? account) => panel.ShowLogin(account);
    public void Rename(Account account) => panel.ShowRename(account);
    public void Remove(Account account) => panel.ShowRemove(account);
    public void OpenDesktop(Account account) => panel.ShowDesktopChoice(account);
    public void OpenDesktopChoice(Account account, bool normal) { }
    public void SaveNickname(Account account, string name) =>
        Update(a => a.Number == account.Number ? a with { Nickname = name } : a);

    public Task SwitchAsync(Account account)
    {
        Update(a => a with { Active = a.Number == account.Number });
        return Task.CompletedTask;
    }

    public Task RemoveAccountAsync(Account account)
    {
        Accounts = [.. Accounts.Where(a => a.Number != account.Number)];
        panel.UpdateContent();
        return Task.CompletedTask;
    }

    public void Quit()
    {
        panel.Shutdown();
        ExitThread();
    }
}
