using System.Drawing.Drawing2D;
using Microsoft.Win32;

namespace TrocaConta;

/// O painel que abre ao clicar no ícone. Desenhado à mão; `hits` guarda o que é clicável.
class Panel : Form
{
    readonly TrayApp app;
    readonly System.Windows.Forms.Timer clock = new() { Interval = 1000 };
    readonly List<(RectangleF Area, Action Click)> hits = [];
    DateTime hiddenAt;
    float scale = 1;
    bool dark;

    Color Back => dark ? Color.FromArgb(32, 32, 32) : Color.FromArgb(243, 243, 243);
    Color Card => dark ? Color.FromArgb(45, 45, 45) : Color.White;
    Color Hover => dark ? Color.FromArgb(56, 56, 56) : Color.FromArgb(233, 233, 233);
    Color Fore => dark ? Color.White : Color.FromArgb(26, 26, 26);
    Color Muted => dark ? Color.FromArgb(170, 170, 170) : Color.FromArgb(96, 96, 96);
    Color Track => dark ? Color.FromArgb(75, 75, 75) : Color.FromArgb(222, 222, 222);
    static readonly Color Accent = Color.FromArgb(0, 103, 192);

    public static Color LevelColor(double pct) =>
        pct >= 90 ? Color.FromArgb(196, 43, 28) : pct >= 75 ? Color.FromArgb(202, 100, 0) : Accent;

    public Panel(TrayApp app)
    {
        this.app = app;
        Text = "Troca Conta";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        KeyPreview = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        clock.Tick += (_, _) => Invalidate();
        _ = Handle;
    }

    public void Toggle()
    {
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
        dark = WindowsIsDark();
        Place();
        Show();
        Activate();
        clock.Start();
        if (refresh) _ = app.RefreshAsync();
    }

    public void UpdateContent()
    {
        if (!Visible) return;
        Place();
        Invalidate();
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        hiddenAt = DateTime.Now;
        clock.Stop();
        Hide();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
        base.OnFormClosing(e);
    }

    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Hide(); }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        Cursor = hits.Any(h => h.Area.Contains(e.X / scale, e.Y / scale)) ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e) => Invalidate();
    protected override void OnMouseClick(MouseEventArgs e)
    {
        var hit = hits.LastOrDefault(h => h.Area.Contains(e.X / scale, e.Y / scale));
        if (e.Button == MouseButtons.Left) hit.Click?.Invoke();
        Invalidate();
    }

    /// Mede o conteúdo e encosta o painel no canto da área de trabalho, ao lado do relógio.
    void Place()
    {
        scale = DeviceDpi / 96f;
        using var g = CreateGraphics();
        g.ScaleTransform(scale, scale);
        var size = new Size((int)(PanelWidth * scale), (int)Math.Ceiling(Render(g) * scale));
        var area = Screen.PrimaryScreen!.WorkingArea;
        var margin = (int)(12 * scale);
        Bounds = new Rectangle(area.Right - size.Width - margin,
            Math.Max(area.Top, area.Bottom - size.Height - margin), size.Width, size.Height);
        using var path = Round(new RectangleF(0, 0, Width, Height), 10 * scale);
        Region = new Region(path);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Back);
        e.Graphics.ScaleTransform(scale, scale);
        Render(e.Graphics);
    }

    const float PanelWidth = 340, Pad = 12;

    /// Desenha tudo em unidades de 96 dpi e devolve a altura usada.
    float Render(Graphics g)
    {
        hits.Clear();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        using var title = new Font("Segoe UI", 14, FontStyle.Bold, GraphicsUnit.Pixel);
        using var body = new Font("Segoe UI", 13, GraphicsUnit.Pixel);
        using var small = new Font("Segoe UI", 11.5f, GraphicsUnit.Pixel);
        const float inner = PanelWidth - 2 * Pad;
        float y = Pad;

        Write(g, "Troca Conta", title, Fore, Pad + 4, y, 180);
        var refresh = new RectangleF(PanelWidth - Pad - 90, y - 3, 90, 24);
        if (!app.Busy) Clickable(g, refresh, () => _ = app.RefreshAsync(), 6);
        Write(g, app.Busy ? "Atualizando…" : "Atualizar", small, Muted, refresh.X, y + 1, refresh.Width - 6, StringAlignment.Far);
        y += 30;

        if (app.Message is { } message)
        {
            var height = g.MeasureString(message, small, (int)inner - 8).Height;
            using var brush = new SolidBrush(app.IsError ? LevelColor(80) : Muted);
            g.DrawString(message, small, brush, new RectangleF(Pad + 4, y, inner - 8, height + 2));
            y += height + 8;
        }
        if (app.Accounts.Count == 0 && !app.IsError)
        {
            Write(g, !app.Loaded ? "Lendo as contas…" : "Nenhuma conta cadastrada ainda. Comece por aqui:", small, Muted, Pad + 4, y, inner);
            y += 26;
        }

        foreach (var account in app.Accounts)
        {
            y += DrawAccount(g, account, y, inner, body, small) + 8;
        }

        // A conta logada no Claude Code ainda não está entre as salvas.
        if (app.Loaded && !app.Accounts.Exists(a => a.Active))
            y += Row(g, y, inner, body, "Salvar a conta em uso no Claude Code", null, () => _ = app.SaveCurrentAsync());
        y += Row(g, y, inner, body, "Adicionar outra conta…", null, () => app.Login(null));
        y += Row(g, y, inner, body, "Trocar ao chegar no limite", app.AutoSwitch, () => app.AutoSwitch = !app.AutoSwitch);
        y += Row(g, y, inner, body, "Iniciar com o Windows", app.StartWithWindows, () => app.StartWithWindows = !app.StartWithWindows);
        y += Row(g, y, inner, body, "Sair", null, app.Quit);
        return y + Pad - 4;
    }

    float DrawAccount(Graphics g, Account account, float y, float width, Font body, Font small)
    {
        var usage = account.NeedsLogin ? null : account.Shown;
        List<(string Title, Window Window)> scoped =
            [.. (usage?.Scoped ?? []).Select(w => ($"Semana · {w.Name ?? "modelo"}", w))];
        var content = usage is null ? 72f : 104 + scoped.Count * 48;
        var height = content + 32;
        var area = new RectangleF(Pad, y, width, height);

        using (var path = Round(area, 8))
        using (var brush = new SolidBrush(Card))
            g.FillPath(brush, path);
        if (!app.Switching && account.NeedsLogin) Clickable(g, area, () => app.Login(account), 8);
        else if (!app.Switching && !account.Active) Clickable(g, area, () => _ = app.SwitchAsync(account), 8);
        if (account.Active)
        {
            using var path = Round(area, 8);
            using var pen = new Pen(Accent, 1.5f);
            g.DrawPath(pen, path);
        }

        float x = area.X + 12, w = area.Width - 24;
        Write(g, account.Name, body, Fore, x, y + 9, w - 70);
        if (account.NeedsLogin)
            Write(g, "Entrar", small, dark ? Color.FromArgb(96, 176, 240) : Accent, area.Right - 72, y + 11, 60, StringAlignment.Far);
        else
            Radio(g, account.Active, area.Right - 28, y + 11);
        string?[] details = [account.Name == account.Email ? null : account.Email, account.Plan?.Label,
            account.IsStale ? "leitura antiga" : null];
        var subtitle = string.Join(" · ", details.Where(d => !string.IsNullOrEmpty(d)));
        Write(g, subtitle == "" ? $"Conta {account.Number}" : subtitle, small, Muted, x, y + 27, w);

        if (account.UsageStatus != "api_key") DesktopButton(g, account, x + w - 128, y + content - 2, small);
        TextButton(g, "Renomear", x - 6, y + content - 2, 64, small, () => app.Rename(account));
        TextButton(g, "Remover", x + 60, y + content - 2, 60, small, () => app.Remove(account));

        if (usage is null)
        {
            Write(g, account.StatusText, small, Muted, x, y + 47, w);
            return height;
        }
        var half = (w - 16) / 2;
        if (usage.FiveHour is { } five) Meter(g, "Sessão (5 h)", five, x, y + 52, half, small);
        if (usage.SevenDay is { } seven)
            Meter(g, "Semana", seven, usage.FiveHour is null ? x : x + half + 16, y + 52, usage.FiveHour is null ? w : half, small);
        for (var i = 0; i < scoped.Count; i++)
            Meter(g, scoped[i].Title, scoped[i].Window, x, y + 100 + i * 48, w, small);
        return height;
    }

    void Radio(Graphics g, bool selected, float x, float y)
    {
        if (selected)
        {
            using var fill = new SolidBrush(Accent);
            g.FillEllipse(fill, x, y, 16, 16);
            g.FillEllipse(Brushes.White, x + 4.5f, y + 4.5f, 7, 7);
            return;
        }
        using var pen = new Pen(Muted, 1.5f);
        g.DrawEllipse(pen, x + 0.75f, y + 0.75f, 14.5f, 14.5f);
    }

    void TextButton(Graphics g, string text, float x, float y, float width, Font font, Action click)
    {
        Clickable(g, new RectangleF(x, y, width, 24), click, 5);
        Write(g, text, font, Muted, x, y + 4, width, StringAlignment.Center);
    }

    void DesktopButton(Graphics g, Account account, float x, float y, Font font)
    {
        var area = new RectangleF(x, y, 128, 24);
        if (app.OpeningDesktop is null) Clickable(g, area, () => app.OpenDesktop(account), 5);
        using (var path = Round(area, 5))
        using (var pen = new Pen(Track))
            g.DrawPath(pen, path);
        var opening = app.OpeningDesktop == account.Number;
        Write(g, opening ? "Abrindo…" : "Abrir no Desktop", font, app.OpeningDesktop is null ? Fore : Muted,
            x, y + 4, area.Width, StringAlignment.Center);
    }

    void Meter(Graphics g, string title, Window window, float x, float y, float width, Font font)
    {
        Write(g, title, font, Fore, x, y, width - 38);
        Write(g, TrayApp.Percent(window), font, Fore, x + width - 40, y, 40, StringAlignment.Far);
        var pct = window.CurrentPct ?? 0;
        using (var track = new SolidBrush(Track))
        using (var path = Round(new RectangleF(x, y + 19, width, 4), 2))
            g.FillPath(track, path);
        var filled = (float)(width * Math.Clamp(pct / 100, 0, 1));
        if (filled >= 1)
        {
            using var brush = new SolidBrush(LevelColor(pct));
            using var path = Round(new RectangleF(x, y + 19, Math.Max(filled, 4), 4), 2);
            g.FillPath(brush, path);
        }
        Write(g, ResetText(window), font, Muted, x, y + 27, width);
    }

    static string ResetText(Window window)
    {
        if (window.ResetsAt is not { } at) return "Sem uso recente";
        var left = at - DateTimeOffset.Now;
        if (left <= TimeSpan.Zero) return "Liberado";
        return left.Days > 0 ? $"Libera em {left.Days}d {left.Hours:00}h {left.Minutes:00}m"
            : left.Hours > 0 ? $"Libera em {left.Hours}h {left.Minutes:00}m {left.Seconds:00}s"
            : $"Libera em {left.Minutes}m {left.Seconds:00}s";
    }

    float Row(Graphics g, float y, float width, Font font, string text, bool? isOn, Action click)
    {
        Clickable(g, new RectangleF(Pad, y, width, 30), click, 6);
        Write(g, text, font, Fore, Pad + 12, y + 6, width - 70);
        if (isOn is { } on)
        {
            var area = new RectangleF(Pad + width - 46, y + 7, 34, 17);
            using var path = Round(area, 8.5f);
            using var brush = new SolidBrush(on ? Accent : Muted);
            g.FillPath(brush, path);
            g.FillEllipse(Brushes.White, on ? area.Right - 14.5f : area.X + 2.5f, area.Y + 2.5f, 12, 12);
        }
        return 30;
    }

    void Clickable(Graphics g, RectangleF area, Action click, float radius)
    {
        hits.Add((area, click));
        var mouse = PointToClient(MousePosition);
        if (!area.Contains(mouse.X / scale, mouse.Y / scale)) return;
        using var path = Round(area, radius);
        using var brush = new SolidBrush(Hover);
        g.FillPath(brush, path);
    }

    static void Write(Graphics g, string text, Font font, Color color, float x, float y, float width,
        StringAlignment align = StringAlignment.Near)
    {
        using var brush = new SolidBrush(color);
        using var format = new StringFormat(StringFormat.GenericTypographic)
            { Alignment = align, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(text, font, brush, new RectangleF(x, y, width, font.Height + 4), format);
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
