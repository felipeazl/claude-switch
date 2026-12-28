using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ClaudeSwitch;

/// O que o painel lê e aciona no app. Separado para o programa de teste desenhar o painel sem o TrayApp.
interface IPanelHost
{
    List<Account> Accounts { get; }
    bool Loaded { get; }
    string? Message { get; }
    bool IsError { get; }
    bool Busy { get; }
    bool Switching { get; }
    int? OpeningDesktop { get; }
    bool AutoSwitch { get; set; }
    bool StartWithWindows { get; set; }
    bool DesktopLauncherExists();
    bool IsDesktopNormal(Account account);
    void SetDesktopNormal(Account account, bool normal);
    Task RefreshAsync(bool wait = false);
    Task SaveCurrentAsync();
    Task SwitchAsync(Account account);
    void Login(Account? account);
    void Rename(Account account);
    void Remove(Account account);
    void SaveNickname(Account account, string name);
    Task RemoveAccountAsync(Account account);
    Task CompleteLoginAsync(bool added);
    void OpenDesktop(Account account);
    void OpenDesktopChoice(Account account, bool normal);
    void Quit();
}

/// Altura e deslocamento do painel em pixels lógicos (96 dpi).
public readonly record struct PanelLayout(float Height, float Offset, float MaxOffset, float ShownList);

/// O painel que abre ao clicar no ícone. Desenhado à mão; `hits` guarda o que é clicável.
class Panel : Form
{
    const int IntroMs = 150, IntroPx = 8;
    internal const float PanelWidth = 340, Pad = 12, Inner = PanelWidth - 2 * Pad;
    const float RowHeight = 30, DividerHeight = 13, ActionHeight = 32, ActionGap = 8;
    const float CardPad = 12, CardBottomPad = 12, SubtitleTop = 32, MetersTop = 58, MeterStep = 48;
    const float StatusTop = 58, RejectedStep = 24;
    internal const float ButtonSize = 28;

    readonly IPanelHost app;
    readonly Rectangle? areaOverride;
    readonly float scaleOverride;
    readonly System.Windows.Forms.Timer clock = new() { Interval = 1000 };
    readonly System.Windows.Forms.Timer intro = new() { Interval = 15 };
    readonly System.Windows.Forms.Timer spin = new() { Interval = 30 };
    readonly List<(RectangleF Area, Action Click)> hits = [];
    readonly List<PanelControl> controls = [];
    readonly List<(DateTimeOffset? At, string Text)> resets = [];
    DateTime hiddenAt;
    long introStarted;
    float scale = 1;
    float offset;
    PanelLayout layout;
    RectangleF? hitClip;
    RectangleF listViewport;
    Rectangle finalBounds;
    Size regionSize;
    float regionScale;
    Font? titleFont, nameFont, bodyFont, smallFont;
    float fontScale;
    bool hasDesktop;
    bool dark;
    bool menuDeactivated;
    bool animating;
    int introOffset;
    int spinAngle;
    string? focusKey;
    bool keyboardMode;
    ContextMenuStrip? accountMenu;
    readonly List<ContextMenuStrip> closedMenus = [];
    bool? dwmCorners;
    float listTop;
    PanelScreen? screen;

    /// O programa de teste desliga a animação sem mexer no Windows.
    internal static Func<bool> AnimationsEnabled { get; set; } = SystemAnimationsEnabled;

    /// A demonstração escolhe o tema das imagens sem mexer no Windows.
    internal static bool? DarkOverride { get; set; }

    static Color Hex(int rgb) => Color.FromArgb((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);

    public static readonly Color Accent = Hex(0xD97757);

    internal Color Back => dark ? Hex(0x242322) : Hex(0xF6F4F1);
    internal Color Card => dark ? Hex(0x302E2C) : Hex(0xFFFFFF);
    internal Color Hover => dark ? Hex(0x3D3A37) : Hex(0xECE8E3);
    internal Color Fore => dark ? Hex(0xF3F1EE) : Hex(0x262321);
    internal Color Muted => dark ? Hex(0xB5B0A9) : Hex(0x645E57);
    internal Color Track => dark ? Hex(0x4B4845) : Hex(0xDDD8D2);
    internal Color Border => dark ? Hex(0x5A5652) : Hex(0xC9C3BC);
    internal Color AccentText => dark ? Hex(0xF0A58A) : Hex(0xA8482A);
    internal Color Error => ErrorColor(dark);
    internal Font TitleFont => titleFont!;
    internal Font NameFont => nameFont!;
    internal Font BodyFont => bodyFont!;
    internal Font SmallFont => smallFont!;
    internal PanelScreen? ActiveScreen => screen;
    internal IPanelHost App => app;
    internal bool KeyboardMode => keyboardMode;
    internal bool Dark => dark;

    public static Color ErrorColor(bool dark) => dark ? Hex(0xFF9C85) : Hex(0xA8321C);

    /// Cor do preenchimento da barra de uso (o número usa LevelTextColor).
    public static Color LevelColor(double pct, bool dark) =>
        pct >= 90 ? LevelHighBar(dark) : pct >= 75 ? LevelMidBar(dark) : Accent;

    /// Cor do número de uso; abaixo de 75% fica na cor normal do texto.
    public static Color LevelTextColor(double pct, bool dark) =>
        pct >= 90 ? LevelHigh(dark) : pct >= 75 ? LevelMid(dark) : dark ? Hex(0xF3F1EE) : Hex(0x262321);

    static Color LevelMid(bool dark) => dark ? Hex(0xE5B53A) : Hex(0x856000);
    static Color LevelMidBar(bool dark) => dark ? Hex(0xE5B53A) : Hex(0xD9A300);
    static Color LevelHigh(bool dark) => dark ? Hex(0xFF8A8A) : Hex(0xBE2D24);
    static Color LevelHighBar(bool dark) => dark ? Hex(0xEF4444) : Hex(0xBE2D24);

    sealed record PanelControl(string Key, RectangleF Area, RectangleF HitArea, bool InList, float Radius, Action Click);

    sealed record MeterRow(string Title, double? Pct, string Footer, bool Clamp, bool Half,
        DateTimeOffset? ResetAt, string? ResetText);

    public Panel(IPanelHost app) : this(app, null, 0) { }

    // O programa de teste passa a área e a escala para desenhar sem depender da tela real.
    public Panel(IPanelHost app, Rectangle? area, float scale)
    {
        this.app = app;
        areaOverride = area;
        scaleOverride = scale;
        Text = "Claude Switch";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        KeyPreview = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        // O relógio só redesenha quando um tempo restante muda.
        clock.Tick += (_, _) => { if (resets.Any(r => r.At is { } at && RemainingText(at) != r.Text)) Invalidate(); };
        intro.Tick += (_, _) => IntroTick();
        spin.Tick += (_, _) => { spinAngle = (spinAngle + 12) % 360; Invalidate(); };
        _ = Handle;
    }

    public void Toggle()
    {
        // Com o login aberto, o ícone só traz o painel para a frente; não esconde nem reinicia.
        if (screen is { KeepsOpen: true })
        {
            if (!Visible) Open(refresh: false);
            else { Activate(); BringToFront(); }
            return;
        }
        // Clicar no ícone com o painel aberto já o esconde (perde o foco): não reabrir.
        if (Visible || DateTime.Now - hiddenAt < TimeSpan.FromMilliseconds(300)) { Hide(); return; }
        Open();
    }

    public static bool WindowsIsDark() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
            "AppsUseLightTheme", 1) is 0;

    /// `refresh: false` mantém na tela a mensagem da última ação.
    public void Open(bool refresh = true)
    {
        CancelIntro();
        dark = DarkOverride ?? WindowsIsDark();
        if (screen is null)
        {
            offset = 0;
            focusKey = null;
            keyboardMode = false;
        }
        hasDesktop = app.DesktopLauncherExists();
        Place();
        SyncSpin();
        var animate = !Visible && AnimationsEnabled();
        if (animate)
        {
            animating = true;
            introOffset = (int)Math.Round(IntroPx * scale);
            Opacity = 0;
            ApplyBounds();
        }
        else Opacity = 1;
        Show();
        Activate();
        // Primeiro desenho na tela; só depois o cswap pode começar a rodar.
        Invalidate();
        Update();
        clock.Start();
        if (animate)
        {
            introStarted = Environment.TickCount64;
            intro.Start();
        }
        if (refresh && screen is null) _ = app.RefreshAsync();
    }

    public void UpdateContent()
    {
        if (!Visible) return;
        // A leitura automática não pode redesenhar por cima do campo nem tirar o foco do login.
        if (screen is { KeepsOpen: true }) return;
        Place();
        SyncSpin();
        Invalidate();
    }

    /// Recalcula a tela interna depois de mudar um texto ou estado.
    internal void RefreshScreen()
    {
        if (!Visible) return;
        Place();
        SyncSpin();
        Invalidate();
        Update();
    }

    internal void GoBack()
    {
        if (screen is null) { Hide(); return; }
        ReturnToList();
    }

    internal void ReturnToList()
    {
        CloseScreen();
        if (!Visible) return;
        Place();
        SyncSpin();
        Invalidate();
        Update();
    }

    internal void Shutdown()
    {
        CloseScreen();
        Hide();
    }

    void CloseScreen()
    {
        if (screen is not { } current) return;
        screen = null;
        current.Leave();
        current.Detach();
        focusKey = null;
        keyboardMode = false;
    }

    internal void ShowLogin(Account? account)
    {
        if (screen is LoginScreen existing)
        {
            if (!Visible) Open(refresh: false);
            else { Activate(); BringToFront(); }
            return;
        }
        PresentScreen(new LoginScreen(this, account));
    }

    internal void ShowRename(Account account) => PresentScreen(new RenameScreen(this, account));

    internal void ShowRemove(Account account) => PresentScreen(new RemoveScreen(this, account));

    internal void ShowDesktopChoice(Account account) => PresentScreen(new DesktopChoiceScreen(this, account));

    void PresentScreen(PanelScreen next)
    {
        CloseScreen();
        screen = next;
        next.Attach();
        focusKey = null;
        keyboardMode = false;
        offset = 0;
        if (!Visible) Open(refresh: false);
        else Place();
        next.Enter();
        Place();
        next.PositionControls();
        Invalidate();
        Update();
    }

    internal void FocusControl(string key, bool showRing)
    {
        focusKey = key;
        keyboardMode = showRing;
        screen?.SyncFocus(key);
        Invalidate();
    }

    internal void NoteFieldFocus(string key)
    {
        focusKey = key;
        Invalidate();
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        // O menu "⋯" é filho nativo do painel: só esconde quando o menu fechar sem ele voltar ao foco.
        if (accountMenu is not null)
        {
            menuDeactivated = true;
            return;
        }
        // O login continua aberto mesmo quando o navegador vai para a frente.
        if (screen is { KeepsOpen: true }) return;
        HideDeactivated();
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        menuDeactivated = false;
    }

    void HideDeactivated()
    {
        hiddenAt = DateTime.Now;
        clock.Stop();
        Hide();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (!Visible)
        {
            CancelIntro();
            StopSpin();
            accountMenu?.Close();
            CloseScreen();
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
        base.OnFormClosing(e);
    }

    void IntroTick()
    {
        var elapsed = Math.Max(0, Environment.TickCount64 - introStarted);
        if (elapsed >= IntroMs)
        {
            CancelIntro();
            Invalidate();
            return;
        }
        var t = (double)elapsed / IntroMs;
        Opacity = t;
        introOffset = (int)Math.Round((1 - t) * IntroPx * scale);
        ApplyBounds();
    }

    void CancelIntro()
    {
        intro.Stop();
        animating = false;
        introOffset = 0;
        Opacity = 1;
        if (!finalBounds.IsEmpty) ApplyBounds();
    }

    void ApplyBounds()
    {
        if (finalBounds.IsEmpty) return;
        var bounds = animating
            ? new Rectangle(finalBounds.X, finalBounds.Y + introOffset, finalBounds.Width, finalBounds.Height)
            : finalBounds;
        if (Bounds != bounds) Bounds = bounds;
    }

    void SyncSpin()
    {
        if (app.Busy && AnimationsEnabled())
        {
            if (!spin.Enabled) spin.Start();
            return;
        }
        StopSpin();
    }

    void StopSpin()
    {
        if (spin.Enabled) spin.Stop();
        spinAngle = 0;
    }

    protected override bool IsInputKey(Keys keyData) =>
        (keyData & Keys.KeyCode) is Keys.Tab or Keys.Enter or Keys.Space || base.IsInputKey(keyData);

    protected override bool ProcessTabKey(bool forward)
    {
        // Com o foco no TextBox o WinForms consome o Tab antes do OnKeyDown; segue a ordem da tela.
        MoveFocus(forward ? 1 : -1);
        return true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (screen is not null)
        {
            if (e.KeyCode == Keys.Escape)
            {
                GoBack();
                e.Handled = e.SuppressKeyPress = true;
                return;
            }
            if (e.KeyCode == Keys.Enter && screen.HasNativeFocus)
            {
                screen.SubmitField();
                e.Handled = e.SuppressKeyPress = true;
                return;
            }
            if (e.KeyCode == Keys.Space && screen.HasNativeFocus)
            {
                base.OnKeyDown(e);
                return;
            }
        }
        switch (e.KeyCode)
        {
            case Keys.Escape:
                Hide();
                e.Handled = true;
                break;
            case Keys.Tab:
                MoveFocus(e.Shift ? -1 : 1);
                e.Handled = e.SuppressKeyPress = true;
                return;
            case Keys.Enter:
            case Keys.Space:
                ActivateFocus();
                e.Handled = e.SuppressKeyPress = true;
                return;
        }
        base.OnKeyDown(e);
    }

    void MoveFocus(int step)
    {
        keyboardMode = true;
        if (controls.Count == 0) { focusKey = null; Invalidate(); return; }
        var current = focusKey is null ? -1 : controls.FindIndex(c => c.Key == focusKey);
        var next = current < 0 ? (step > 0 ? 0 : controls.Count - 1)
            : (current + step + controls.Count) % controls.Count;
        focusKey = controls[next].Key;
        screen?.SyncFocus(focusKey);
        EnsureFocusVisible();
        Invalidate();
    }

    void EnsureFocusVisible()
    {
        if (focusKey is null || listViewport.IsEmpty) return;
        if (controls.Find(c => c.Key == focusKey) is not { InList: true } control) return;
        var top = control.Area.Top;
        var bottom = control.Area.Bottom;
        if (top < listViewport.Top) offset -= listViewport.Top - top;
        else if (bottom > listViewport.Bottom) offset += bottom - listViewport.Bottom;
        offset = Math.Clamp(offset, 0, layout.MaxOffset);
    }

    void ActivateFocus()
    {
        if (!keyboardMode || focusKey is null) return;
        controls.Find(c => c.Key == focusKey)?.Click();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        Cursor = hits.Any(h => h.Area.Contains(e.X / scale, e.Y / scale)) ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e) => Invalidate();

    protected override void OnMouseClick(MouseEventArgs e)
    {
        var hit = hits.LastOrDefault(h => h.Area.Contains(e.X / scale, e.Y / scale));
        if (e.Button == MouseButtons.Left)
        {
            if (hit.Click is not null)
            {
                keyboardMode = false;
                screen?.SyncFocus(null);
                hit.Click.Invoke();
            }
        }
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (layout.MaxOffset > 0)
        {
            // Uma volta da roda anda 60 px lógicos; o deslocamento não passa do conteúdo.
            offset = Math.Clamp(offset - e.Delta / 120f * 60, 0, layout.MaxOffset);
            Invalidate();
        }
        base.OnMouseWheel(e);
    }

    /// Mede o conteúdo e encosta o painel no canto da área de trabalho, ao lado do relógio.
    void Place()
    {
        scale = scaleOverride > 0 ? scaleOverride : DeviceDpi / 96f;
        EnsureFonts();
        var area = areaOverride ?? Screen.PrimaryScreen!.WorkingArea;
        var margin = (int)Math.Round(Pad * scale);
        var available = (area.Height - 2 * margin) / scale;
        using var g = CreateGraphics();
        layout = screen is not null
            ? Fit(screen.ContentHeight(g), 0, 0, available, 0)
            : Measure(g, available, offset);
        offset = layout.Offset;
        var width = (int)Math.Ceiling(PanelWidth * scale);
        var height = (int)Math.Ceiling(layout.Height * scale);
        finalBounds = new Rectangle(area.Right - width - margin,
            Math.Max(area.Top, area.Bottom - height - margin), width, height);
        ApplyBounds();
        if (finalBounds.Size != regionSize || scale != regionScale)
        {
            regionSize = finalBounds.Size;
            regionScale = scale;
            ApplyRegion();
        }
        screen?.PositionControls();
    }

    void ApplyRegion()
    {
        if (UseDwmCorners())
        {
            if (Region is { } old) { Region = null; old.Dispose(); }
            return;
        }
        using var path = Round(new RectangleF(0, 0, finalBounds.Width, finalBounds.Height), 10 * scale);
        var previous = Region;
        Region = new Region(path);
        previous?.Dispose();
    }

    bool UseDwmCorners()
    {
        if (dwmCorners is { } known) return known;
        var preference = DwmRound;
        try { dwmCorners = DwmSetWindowAttribute(Handle, DwmCornerPreference, ref preference, sizeof(int)) == 0; }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { dwmCorners = false; }
        return dwmCorners.Value;
    }

    const int DwmCornerPreference = 33, DwmRound = 2;

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    protected override void OnPaint(PaintEventArgs e)
    {
        EnsureFonts();
        e.Graphics.Clear(Back);
        e.Graphics.ScaleTransform(scale, scale);
        Render(e.Graphics);
    }

    /// O painel inteiro em uma imagem, mesmo maior que a tela (o Windows cortaria a janela).
    internal Bitmap Snapshot()
    {
        var image = new Bitmap(finalBounds.Width, finalBounds.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        var area = new Rectangle(Point.Empty, image.Size);
        // O mesmo buffer que a tela usa: direto no Bitmap, o GDI mistura as bordas do texto com preto.
        using var screenGraphics = CreateGraphics();
        using var buffer = BufferedGraphicsManager.Current.Allocate(screenGraphics, area);
        OnPaint(new PaintEventArgs(buffer.Graphics, area));
        using var g = Graphics.FromImage(image);
        buffer.Render(g);
        return image;
    }

    void EnsureFonts()
    {
        if (titleFont is not null && fontScale == scale) return;
        DisposeFonts();
        fontScale = scale;
        titleFont = NewFont(14, FontStyle.Bold);
        nameFont = NewFont(13, FontStyle.Bold);
        bodyFont = NewFont(13, FontStyle.Regular);
        smallFont = NewFont(12, FontStyle.Regular);
    }

    Font NewFont(float size, FontStyle style) =>
        new("Segoe UI", Math.Max(1, (float)Math.Round(size * scale, MidpointRounding.AwayFromZero)), style, GraphicsUnit.Pixel);

    void DisposeFonts()
    {
        titleFont?.Dispose();
        nameFont?.Dispose();
        bodyFont?.Dispose();
        smallFont?.Dispose();
        titleFont = nameFont = bodyFont = smallFont = null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            clock.Stop();
            intro.Stop();
            spin.Stop();
            clock.Dispose();
            intro.Dispose();
            spin.Dispose();
            accountMenu?.Dispose();
            foreach (var menu in closedMenus) menu.Dispose();
            closedMenus.Clear();
            CloseScreen();
            DisposeFonts();
        }
        base.Dispose(disposing);
    }

    static bool SystemAnimationsEnabled() =>
        SystemParametersInfo(SpiGetClientAreaAnimation, 0, out var enabled, 0) && enabled != 0;

    const int SpiGetClientAreaAnimation = 0x1042;

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool SystemParametersInfo(int action, int param, out int value, int winIni);

    /// Altura do painel e deslocamento da lista (pixels lógicos) para o conteúdo caber na área disponível.
    public static PanelLayout Fit(float top, float list, float bottom, float available, float offset)
    {
        var height = Math.Min(top + list + bottom, Math.Max(0, available));
        var shown = Math.Max(0, Math.Min(list, height - top - bottom));
        // A soma em float pode deixar uma sobra mínima que desenharia um indicador falso.
        if (list - shown < 0.001f) shown = list;
        var maxOffset = Math.Max(0, list - shown);
        return new PanelLayout(height, Math.Clamp(offset, 0, maxOffset), maxOffset, shown);
    }

    internal static bool HasAction(Account account) => account.NeedsLogin || account.ForeignCredential || !account.Active;

    internal static string ActionLabel(Account account) =>
        account.NeedsLogin ? Strings.SignInAgain : account.ForeignCredential ? Strings.RestoreLogin : Strings.UseThisAccount;

    internal static bool HasDesktopButton(Account account, bool desktopAvailable) =>
        desktopAvailable && account.UsageStatus != "api_key";

    internal static string DesktopButtonLabel(Account account, int? openingDesktop) =>
        openingDesktop == account.Number ? Strings.Opening : Strings.OpenInDesktop;

    static Usage? ShownUsage(Account account) =>
        account.NeedsLogin || account.ForeignCredential ? null : account.Shown;

    static List<MeterRow> MeterRows(Usage usage)
    {
        var rows = new List<MeterRow>();
        // Sessão e semana ficam lado a lado só quando as duas existem.
        var paired = usage.FiveHour is not null && usage.SevenDay is not null;
        if (usage.FiveHour is { } five) rows.Add(WindowRow(Strings.Session, five, paired));
        if (usage.SevenDay is { } seven) rows.Add(WindowRow(Strings.Week, seven, paired));
        foreach (var window in usage.Scoped ?? [])
            rows.Add(WindowRow(string.Format(Strings.WeekModel, window.Name ?? Strings.Model), window, false));
        if (usage.Spend is { } spend) rows.Add(SpendRow(spend));
        return rows;
    }

    static MeterRow WindowRow(string title, Window window, bool half)
    {
        var reset = window.ResetsAt is null ? null : RemainingText(window.ResetsAt);
        return new MeterRow(title, window.CurrentPct, reset ?? RemainingText(null), false, half, window.ResetsAt, reset);
    }

    static MeterRow SpendRow(Spend spend)
    {
        var reset = spend.ResetsAt is { } at ? RemainingText(at) : null;
        var parts = new[] { SpendText(spend), reset }.Where(t => !string.IsNullOrEmpty(t));
        return new MeterRow(Strings.ExtraUsage, spend.CurrentPct, string.Join(" · ", parts), true, false, spend.ResetsAt, reset);
    }

    static int VisualRows(List<MeterRow> rows)
    {
        var count = 0;
        for (var i = 0; i < rows.Count; i++)
            if (!rows[i].Half || i % 2 == 1) count++;
        return count;
    }

    /// Altura até o fim do conteúdo do cartão (sem margem nem botão), a mesma para medir e desenhar.
    static float ContentHeight(Account account)
    {
        var usage = ShownUsage(account);
        if (usage is null) return StatusTop + 16;
        var rows = VisualRows(MeterRows(usage));
        var rejected = usage.Rejected is null ? 0 : RejectedStep;
        if (rows == 0 && rejected == 0) return SubtitleTop + 16;
        return MetersTop + MeterStep * rows + rejected;
    }

    internal static float AccountHeight(Account account) => AccountHeight(account, false);

    internal static float AccountHeight(Account account, bool desktopAvailable) =>
        ContentHeight(account) + CardBottomPad
        + (HasAction(account) || HasDesktopButton(account, desktopAvailable) ? ActionGap + ActionHeight : 0);

    internal static string MoneyText(double value, string? currency)
    {
        var number = value.ToString("N2", Language.NumberCulture);
        var symbol = currency?.ToUpperInvariant() switch
        {
            null or "" => "",
            "USD" => "US$",
            "BRL" => "R$",
            "EUR" => "€",
            _ => currency ?? "",
        };
        return symbol.Length == 0 ? number : $"{symbol} {number}";
    }

    internal static string SpendText(Spend spend)
    {
        var used = spend.Used is { } u ? MoneyText(u, spend.Currency) : null;
        var limit = spend.Limit is { } l ? MoneyText(l, spend.Currency) : null;
        return (used, limit) switch
        {
            ({ } a, { } b) => string.Format(Strings.SpendOfLimit, a, b),
            ({ } a, null) => a,
            (null, { } b) => string.Format(Strings.SpendLimit, b),
            _ => "",
        };
    }

    internal static string RejectedText(Rejected rejected) =>
        rejected.ReleaseAt is { } at ? $"{Strings.LimitReached} · {RemainingText(at)}" : Strings.LimitReached;

    float TopHeight(Graphics g)
    {
        var y = Pad + 30;
        if (app.Message is { } message)
            y += MessageHeight(g, message) + 8;
        if (app.Accounts.Count == 0 && !app.IsError) y += 26;
        return y;
    }

    float MessageHeight(Graphics g, string message)
    {
        var flags = Flags(StringAlignment.Near, wrap: true);
        return TextSize(g, message, smallFont!, MessageWidthPx, flags).Height / scale;
    }

    int MessageWidthPx => Math.Max(1, Px(Pad + 4 + Inner - 8) - Px(Pad + 4));

    float BottomHeight()
    {
        var rows = 3 + (app.Loaded && !app.Accounts.Exists(a => a.Active) ? 1 : 0);
        return rows * RowHeight + DividerHeight + Pad - 4;
    }

    PanelLayout Measure(Graphics g, float available, float offset)
    {
        var list = 0f;
        foreach (var account in app.Accounts) list += AccountHeight(account, hasDesktop) + 8;
        return Fit(TopHeight(g), list, BottomHeight(), available, offset);
    }

    /// Desenha tudo em unidades de 96 dpi.
    void Render(Graphics g)
    {
        hits.Clear();
        controls.Clear();
        hitClip = null;
        listViewport = default;
        resets.Clear();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (screen is not null)
        {
            screen.Render(g);
            DrawFocus(g);
            return;
        }
        var title = titleFont!;
        var body = bodyFont!;
        var small = smallFont!;
        const float inner = Inner;
        float y = Pad;

        Write(g, "Claude Switch", title, Fore, Pad + 4, y, 220);
        var refresh = new RectangleF(PanelWidth - Pad - ButtonSize, y - 2, ButtonSize, ButtonSize);
        if (!app.Busy) Clickable(g, refresh, () => _ = app.RefreshAsync(), 6, "refresh");
        RefreshIcon(g, refresh, app.Busy ? Muted : Fore, app.Busy ? spinAngle : 0);
        y += 30;

        if (app.Message is { } message)
        {
            var flags = Flags(StringAlignment.Near, wrap: true);
            var height = TextSize(g, message, small, MessageWidthPx, flags).Height;
            TextRenderer.DrawText(g, message, small,
                new Rectangle(Px(Pad + 4), Px(y), MessageWidthPx, height), app.IsError ? Error : Muted, flags);
            y += height / scale + 8;
        }
        if (app.Accounts.Count == 0 && !app.IsError)
        {
            Write(g, !app.Loaded ? Strings.ReadingAccounts : Strings.NoAccounts, small, Muted, Pad + 4, y, inner);
            y += 26;
        }

        // Só a lista de contas rola; cabeçalho, mensagem e opções ficam fixos.
        listTop = y;
        if (layout.ShownList > 0 && app.Accounts.Count > 0)
        {
            var viewport = new RectangleF(Pad, listTop, inner, layout.ShownList);
            listViewport = viewport;
            var state = g.Save();
            g.SetClip(viewport, CombineMode.Intersect);
            hitClip = viewport;
            var listY = listTop - offset;
            foreach (var account in app.Accounts)
                listY += DrawAccount(g, account, listY, inner, body, small) + 8;
            g.Restore(state);
            hitClip = null;
            if (layout.MaxOffset > 0) ScrollIndicator(g, viewport);
        }
        y = listTop + layout.ShownList;

        // A conta logada no Claude Code ainda não está entre as salvas.
        if (app.Loaded && !app.Accounts.Exists(a => a.Active))
            y += Row(g, y, inner, body, "save", Strings.SaveCurrent, null, () => _ = app.SaveCurrentAsync());
        y += Row(g, y, inner, body, "add", Strings.AddAccount, null, () => app.Login(null), plus: true);
        y += Divider(g, y, inner);
        y += Row(g, y, inner, body, "auto", Strings.AutoSwitch, app.AutoSwitch, () => app.AutoSwitch = !app.AutoSwitch);
        y += Row(g, y, inner, body, "start", Strings.StartWithWindows, app.StartWithWindows, () => app.StartWithWindows = !app.StartWithWindows);

        if (focusKey is not null && controls.Find(c => c.Key == focusKey) is null) focusKey = null;
        DrawFocus(g);
    }

    void DrawFocus(Graphics g)
    {
        if (!keyboardMode || focusKey is null) return;
        if (controls.Find(c => c.Key == focusKey) is not { } control) return;
        var state = g.Save();
        if (control.InList) g.SetClip(listViewport, CombineMode.Intersect);
        var ring = RectangleF.Inflate(control.Area, -1, -1);
        if (ring.Width > 0 && ring.Height > 0)
        {
            var radius = Math.Max(1, control.Radius - 1);
            using var path = Round(ring, radius);
            using var pen = new Pen(Accent, 2);
            g.DrawPath(pen, path);
        }
        g.Restore(state);
    }

    void ScrollIndicator(Graphics g, RectangleF viewport)
    {
        var total = layout.ShownList + layout.MaxOffset;
        var thumb = Math.Max(16, viewport.Height * layout.ShownList / total);
        var y = viewport.Y + (viewport.Height - thumb) * offset / layout.MaxOffset;
        using var brush = new SolidBrush(Color.FromArgb(140, Muted));
        using var path = Round(new RectangleF(PanelWidth - Pad + 4, y, 3, thumb), 1.5f);
        g.FillPath(brush, path);
    }

    float DrawAccount(Graphics g, Account account, float y, float width, Font body, Font small)
    {
        var usage = ShownUsage(account);
        var height = AccountHeight(account, hasDesktop);
        var hasDesktopButton = HasDesktopButton(account, hasDesktop);
        var content = height - CardBottomPad - (HasAction(account) || hasDesktopButton ? ActionGap + ActionHeight : 0);
        var area = new RectangleF(Pad, y, width, height);

        using (var path = Round(area, 8))
        using (var brush = new SolidBrush(Card))
            g.FillPath(brush, path);
        if (account.Active)
        {
            // A borda fica dentro da área: o recorte da lista não pode cortá-la.
            using var path = Round(RectangleF.Inflate(area, -0.75f, -0.75f), 7.25f);
            using var pen = new Pen(Accent, 1.5f);
            g.DrawPath(pen, path);
        }

        float x = area.X + CardPad, w = area.Width - 2 * CardPad;
        var menuArea = new RectangleF(area.Right - CardPad - ButtonSize, y + 6, ButtonSize, ButtonSize);
        var nameWidth = menuArea.X - 6 - x;
        Write(g, account.Name, nameFont!, Fore, x, y + 9, Math.Max(1, nameWidth));
        MenuButton(g, account, menuArea);

        var repeatedEmail = app.Accounts.Count(a => a.Email == account.Email) > 1;
        DrawAccountSubtitle(g, account, repeatedEmail, small, x, y + SubtitleTop, w);

        if (usage is null)
        {
            Write(g, account.StatusText, small, Muted, x, y + StatusTop, w);
        }
        else
        {
            var rows = MeterRows(usage);
            var half = (w - 12) / 2;
            var meterY = y + MetersTop;
            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                var rx = row.Half && i % 2 == 1 ? x + half + 12 : x;
                var rw = row.Half ? half : w;
                Meter(g, row, rx, meterY, rw, small);
                if (!row.Half || i % 2 == 1) meterY += MeterStep;
            }
            if (usage.Rejected is { } rejected)
            {
                if (rejected.ReleaseAt is { } at) resets.Add((at, RemainingText(at)));
                Write(g, RejectedText(rejected), small, Fore, x, meterY, w);
            }
        }

        var hasAction = HasAction(account);
        if (hasAction || hasDesktopButton)
        {
            var row = new RectangleF(x, y + content + ActionGap, w, ActionHeight);
            var half = (w - ActionGap) / 2;
            var actionArea = hasDesktopButton ? new RectangleF(row.X, row.Y, half, ActionHeight) : row;
            var desktopArea = hasDesktopButton
                ? new RectangleF(hasAction ? actionArea.Right + ActionGap : row.X, row.Y,
                    hasAction ? half : w, ActionHeight)
                : RectangleF.Empty;
            if (hasAction)
            {
                var label = ActionLabel(account);
                Action action = account.NeedsLogin ? () => app.Login(account) : () => _ = app.SwitchAsync(account);
                // Durante Switching o botão continua visível, mas sem ação.
                var enabled = !app.Switching;
                var emphasized = account.NeedsLogin || account.ForeignCredential;
                ActionButton(g, actionArea, label, $"action:{account.Number}", enabled, emphasized ? AccentText : Fore,
                    enabled ? action : null);
            }
            if (hasDesktopButton)
            {
                var opening = app.OpeningDesktop is not null;
                var enabled = !opening;
                var label = DesktopButtonLabel(account, app.OpeningDesktop);
                ActionButton(g, desktopArea, label, $"desktop:{account.Number}", enabled, Fore,
                    enabled ? () => app.OpenDesktop(account) : null);
            }
        }
        return height;
    }

    void DrawAccountSubtitle(Graphics g, Account account, bool repeatedEmail, Font small, float x, float y, float width)
    {
        var rest = AccountSubtitle(account, repeatedEmail);
        if (!account.Active)
        {
            Write(g, rest == "" ? string.Format(Strings.AccountNumber, account.Number) : rest, small, Muted, x, y, width);
            return;
        }
        var flags = Flags(StringAlignment.Near);
        var left = Px(x);
        var labelWidth = TextRenderer.MeasureText(g, InUseText, small, new Size(10000, int.MaxValue), flags).Width;
        var labelHeight = TextSize(g, InUseText, small, labelWidth, flags).Height;
        TextRenderer.DrawText(g, InUseText, small, new Rectangle(left, Px(y), labelWidth, labelHeight), AccentText, flags);
        if (rest == "") return;
        var restText = $" · {rest}";
        var restLeft = left + labelWidth;
        var restWidth = Math.Max(1, Px(x + width) - restLeft);
        var restHeight = TextSize(g, restText, small, restWidth, flags).Height;
        TextRenderer.DrawText(g, restText, small, new Rectangle(restLeft, Px(y), restWidth, restHeight), Muted, flags);
    }

    static string InUseText => Strings.InUse;

    void MenuButton(Graphics g, Account account, RectangleF area)
    {
        Clickable(g, area, () => OpenAccountMenu(account, area), 6, $"menu:{account.Number}", inList: true);
        var cy = area.Y + area.Height / 2;
        var cx = area.X + area.Width / 2;
        using var brush = new SolidBrush(Fore);
        foreach (var dx in new[] { -5f, 0f, 5f })
            g.FillEllipse(brush, cx + dx - 1.5f, cy - 1.5f, 3, 3);
    }

    void ActionButton(Graphics g, RectangleF area, string label, string key, bool enabled, Color color, Action? click)
    {
        if (click is not null) Clickable(g, area, click, 6, key, inList: true);
        using (var path = Round(RectangleF.Inflate(area, -0.5f, -0.5f), 5.5f))
        using (var pen = new Pen(Border))
            g.DrawPath(pen, path);
        Write(g, label, smallFont!, enabled ? color : Muted, area.X, area.Y + 8, area.Width, StringAlignment.Center);
    }

    void OpenAccountMenu(Account account, RectangleF button)
    {
        CloseAccountMenu();
        foreach (var old in closedMenus) old.Dispose();
        closedMenus.Clear();
        var menu = new ContextMenuStrip
        {
            BackColor = Card,
            ForeColor = Fore,
            ShowImageMargin = false,
            Renderer = new PanelMenuRenderer(Fore, Muted, Card, Hover, Border),
        };
        Action<Action> invoke = action =>
        {
            if (ReferenceEquals(accountMenu, menu)) accountMenu = null;
            menu.Close();
            action();
        };
        if (hasDesktop && account.UsageStatus != "api_key")
        {
            var normal = app.IsDesktopNormal(account);
            menu.Items.Add(new ToolStripMenuItem(normal ? Strings.UseSeparateWindow : Strings.UseRegularDesktop, null,
                (_, _) => invoke(() => app.SetDesktopNormal(account, !normal))));
        }
        menu.Items.Add(new ToolStripMenuItem(Strings.Rename, null, (_, _) => invoke(() => app.Rename(account))));
        menu.Items.Add(new ToolStripMenuItem(Strings.Remove, null, (_, _) => invoke(() => app.Remove(account))));
        menu.Closed += (_, _) =>
        {
            if (ReferenceEquals(accountMenu, menu)) accountMenu = null;
            closedMenus.Add(menu);
            // Esc ou clique no painel fecham o menu com ele ativo; outra janela chega via OnDeactivate.
            if (menuDeactivated)
            {
                menuDeactivated = false;
                if (screen is not { KeepsOpen: true }) HideDeactivated();
            }
            Invalidate();
        };
        menuDeactivated = false;
        accountMenu = menu;
        menu.Show(PointToScreen(new Point(Px(button.Right) - menu.PreferredSize.Width, Px(button.Bottom) + 2)));
    }

    void CloseAccountMenu()
    {
        if (accountMenu is not { } menu) return;
        accountMenu = null;
        menu.Close();
    }

    sealed class MenuPalette(Color card, Color hover, Color border) : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => card;
        public override Color MenuBorder => border;
        public override Color MenuItemBorder => hover;
        public override Color MenuItemSelected => hover;
        public override Color MenuItemSelectedGradientBegin => hover;
        public override Color MenuItemSelectedGradientEnd => hover;
        public override Color MenuItemPressedGradientBegin => hover;
        public override Color MenuItemPressedGradientMiddle => hover;
        public override Color MenuItemPressedGradientEnd => hover;
        public override Color ImageMarginGradientBegin => card;
        public override Color ImageMarginGradientMiddle => card;
        public override Color ImageMarginGradientEnd => card;
        public override Color SeparatorDark => border;
        public override Color SeparatorLight => border;
    }

    sealed class PanelMenuRenderer(Color fore, Color muted, Color card, Color hover, Color border)
        : ToolStripProfessionalRenderer(new MenuPalette(card, hover, border))
    {
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? fore : muted;
            base.OnRenderItemText(e);
        }
    }

    /// O nome pode vir do apelido, do alias ou do padrão; o restante da segunda linha vem na ordem:
    /// plano, "leitura antiga", organização (e-mail repetido com nome escolhido) e e-mail (com nome escolhido).
    internal static string AccountSubtitle(Account account, bool repeatedEmail)
    {
        var custom = !string.IsNullOrEmpty(account.Nickname) || !string.IsNullOrEmpty(account.Alias);
        string?[] details =
        [
            account.Plan?.Label,
            account.IsStale ? Strings.OldReading : null,
            custom && repeatedEmail ? account.OrganizationLabel : null,
            custom ? account.Email : null,
        ];
        return string.Join(" · ", details.Where(d => !string.IsNullOrEmpty(d)));
    }

    void Meter(Graphics g, MeterRow row, float x, float y, float width, Font font)
    {
        Write(g, row.Title, font, Fore, x, y, width - 44);
        var current = row.Pct;
        var pct = current ?? 0;
        Write(g, PercentText(current, row.Clamp), font, current is null ? Muted : LevelTextColor(pct, dark),
            x + width - 44, y, 44, StringAlignment.Far);
        using (var track = new SolidBrush(Track))
        using (var path = Round(new RectangleF(x, y + 19, width, 5), 2.5f))
            g.FillPath(track, path);
        var filled = (float)(width * Math.Clamp(pct / 100, 0, 1));
        if (filled > 0)
        {
            using var brush = new SolidBrush(LevelColor(pct, dark));
            using var path = Round(new RectangleF(x, y + 19, Math.Max(filled, 3), 5), 2.5f);
            g.FillPath(brush, path);
        }
        if (row.ResetAt is { } at && row.ResetText is not null) resets.Add((at, row.ResetText));
        Write(g, row.Footer, font, Muted, x, y + 27, width);
    }

    internal static string PercentText(double? pct, bool clamp) =>
        pct is not { } value ? "—" : $"{Math.Round(clamp ? Math.Clamp(value, 0, 100) : value)}%";

    internal static string ResetText(Window window) => RemainingText(window.ResetsAt);

    /// Tempo até liberar sem segundos: abaixo de 1 minuto vira "menos de 1 min".
    internal static string RemainingText(DateTimeOffset? resetsAt)
    {
        if (resetsAt is not { } at) return Strings.NoRecentUse;
        var left = at - DateTimeOffset.Now;
        if (left <= TimeSpan.Zero) return Strings.Released;
        if (left.TotalSeconds < 60) return Strings.ResetsSoon;
        if (left.Days > 0) return string.Format(Strings.ResetsIn, $"{left.Days}d {left.Hours}h");
        return left.Hours > 0 ? string.Format(Strings.ResetsIn, $"{left.Hours}h {left.Minutes}m")
            : string.Format(Strings.ResetsIn, $"{left.Minutes}m");
    }

    float Row(Graphics g, float y, float width, Font font, string key, string text, bool? isOn, Action click, bool plus = false)
    {
        Clickable(g, new RectangleF(Pad, y, width, RowHeight), click, 6, key);
        var textX = Pad + CardPad;
        if (plus)
        {
            PlusIcon(g, textX + 7, y + RowHeight / 2, Fore);
            textX += 20;
        }
        Write(g, text, font, Fore, textX, y + 6, width - (textX - Pad) - (isOn is null ? 8 : 58));
        if (isOn is { } on)
        {
            var area = new RectangleF(Pad + width - 46, y + 7, 34, 17);
            using var path = Round(area, 8.5f);
            using var brush = new SolidBrush(on ? Accent : dark ? Track : Muted);
            g.FillPath(brush, path);
            g.FillEllipse(Brushes.White, on ? area.Right - 14.5f : area.X + 2.5f, area.Y + 2.5f, 12, 12);
        }
        return RowHeight;
    }

    float Divider(Graphics g, float y, float width)
    {
        using var brush = new SolidBrush(Border);
        g.FillRectangle(brush, Pad + CardPad, y + 6, width - 2 * CardPad, 1);
        return DividerHeight;
    }

    void PlusIcon(Graphics g, float cx, float cy, Color color)
    {
        using var pen = new Pen(color, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(pen, cx - 5, cy, cx + 5, cy);
        g.DrawLine(pen, cx, cy - 5, cx, cy + 5);
    }

    void RefreshIcon(Graphics g, RectangleF area, Color color, float angle)
    {
        var state = g.Save();
        g.TranslateTransform(area.X + area.Width / 2, area.Y + area.Height / 2);
        if (angle != 0) g.RotateTransform(angle);
        using (var arc = new GraphicsPath())
        {
            arc.AddArc(-6, -6, 12, 12, 35, 285);
            using var pen = new Pen(color, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawPath(pen, arc);
        }
        // Ponta da seta no fim do arco, apontando no sentido do giro.
        using (var head = new GraphicsPath())
        {
            head.AddPolygon([new PointF(4.2f, -6.8f), new PointF(7.4f, -3.4f), new PointF(2.6f, -2.4f)]);
            using var brush = new SolidBrush(color);
            g.FillPath(brush, head);
        }
        g.Restore(state);
    }

    internal void Clickable(Graphics g, RectangleF area, Action click, float radius, string key, bool inList = false, bool fillHover = true)
    {
        // Fora da parte visível da lista (inclusive sob as opções fixas) não há clique nem realce.
        var visible = hitClip is { } clip ? RectangleF.Intersect(area, clip) : area;
        var hasHit = visible.Width > 0 && visible.Height > 0;
        controls.Add(new PanelControl(key, area, hasHit ? visible : RectangleF.Empty, inList, radius, click));
        if (!hasHit) return;
        hits.Add((visible, click));
        if (!fillHover) return;
        if (!IsMouseOver(visible)) return;
        using var path = Round(area, radius);
        using var brush = new SolidBrush(Hover);
        g.FillPath(brush, path);
    }

    internal bool IsMouseOver(RectangleF area)
    {
        var mouse = PointToClient(MousePosition);
        return area.Contains(mouse.X / scale, mouse.Y / scale);
    }

    /// Campo nativo aparece na ordem do teclado, mas sem realce de clique no contorno.
    internal void RegisterField(RectangleF area, string key, Action focus)
    {
        controls.Add(new PanelControl(key, area, area, false, 6, focus));
    }

    internal void Button(Graphics g, RectangleF area, string label, string key, bool enabled, Action? click,
        ButtonKind kind = ButtonKind.Secondary)
    {
        if (enabled && click is not null)
            Clickable(g, area, click, 6, key, fillHover: kind != ButtonKind.Primary);
        var textColor = Fore;
        if (kind == ButtonKind.Primary)
        {
            if (enabled)
            {
                using var path = Round(area, 6);
                using var brush = new SolidBrush(IsMouseOver(area) ? PrimaryHover : Accent);
                g.FillPath(brush, path);
                textColor = PrimaryText;
            }
            else
            {
                using var path = Round(area, 6);
                using var brush = new SolidBrush(Hover);
                g.FillPath(brush, path);
                textColor = Muted;
            }
        }
        else
        {
            using var path = Round(RectangleF.Inflate(area, -0.5f, -0.5f), 5.5f);
            using var pen = new Pen(kind == ButtonKind.Danger ? Error : Border);
            g.DrawPath(pen, path);
            textColor = !enabled ? Muted
                : kind == ButtonKind.Danger ? Error
                : kind == ButtonKind.Accent ? AccentText : Fore;
        }
        Write(g, label, smallFont!, textColor, area.X, area.Y + 8, area.Width, StringAlignment.Center);
    }

    static Color PrimaryText => Hex(0x211A17);
    static Color PrimaryHover => Hex(0xE28A6E);

    /// Texto com quebra de linha; devolve a altura desenhada em px lógicos.
    internal float DrawWrapped(Graphics g, string text, Font font, Color color, float x, float y, float width)
    {
        var flags = Flags(StringAlignment.Near, wrap: true);
        var left = Px(x);
        var widthPx = Math.Max(1, Px(x + width) - left);
        var height = TextSize(g, text, font, widthPx, flags).Height;
        TextRenderer.DrawText(g, text, font, new Rectangle(left, Px(y), widthPx, height), color, flags);
        return height / scale;
    }

    internal float TextHeight(Graphics g, string text, Font font, float width, bool wrap = true)
    {
        var flags = Flags(StringAlignment.Near, wrap);
        var widthPx = Math.Max(1, Px(width));
        return TextSize(g, text, font, widthPx, flags).Height / scale;
    }

    /// Gancho do programa de teste para a área de transferência; em uso normal chama a do Windows.
    internal static Action<string> ClipboardWrite { get; set; } = static text => Clipboard.SetText(text);

    internal static bool TryClipboardWrite(string text)
    {
        try
        {
            ClipboardWrite(text);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    const TextFormatFlags BaseText = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix
        | TextFormatFlags.PreserveGraphicsClipping | TextFormatFlags.PreserveGraphicsTranslateTransform;

    static TextFormatFlags Flags(StringAlignment align, bool wrap = false)
    {
        var flags = BaseText | (wrap
            ? TextFormatFlags.WordBreak
            : TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        flags |= align switch
        {
            StringAlignment.Far => TextFormatFlags.Right,
            StringAlignment.Center => TextFormatFlags.HorizontalCenter,
            _ => TextFormatFlags.Left,
        };
        return flags;
    }

    // GDI ignora o ScaleTransform: posição, tamanho e fonte já vão em pixels reais.
    internal int Px(float logical) => (int)Math.Round(logical * scale);

    static Size TextSize(Graphics g, string text, Font font, int widthPx, TextFormatFlags flags) =>
        TextRenderer.MeasureText(g, text, font, new Size(Math.Max(1, widthPx), int.MaxValue), flags);

    internal void Write(Graphics g, string text, Font font, Color color, float x, float y, float width,
        StringAlignment align = StringAlignment.Near)
    {
        var flags = Flags(align);
        var left = Px(x);
        var widthPx = Math.Max(1, Px(x + width) - left);
        var height = TextSize(g, text, font, widthPx, flags).Height;
        TextRenderer.DrawText(g, text, font, new Rectangle(left, Px(y), widthPx, height), color, flags);
    }

    public static GraphicsPath Round(RectangleF r, float radius)
    {
        var d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
