using System.Drawing.Drawing2D;

namespace ClaudeSwitch;

enum ButtonKind
{
    Secondary,
    Primary,
    Danger,
    Accent,
}

/// Tela interna desenhada dentro do painel, no mesmo canto e com o mesmo tema.
abstract class PanelScreen
{
    protected readonly Panel Host;
    protected bool NativeFocus;

    protected PanelScreen(Panel host) => Host = host;

    public abstract string Title { get; }
    public virtual bool KeepsOpen => false;
    public virtual bool HasNativeFocus => NativeFocus;

    public abstract float ContentHeight(Graphics g);
    public abstract void Render(Graphics g);

    public virtual void Attach() { }
    public virtual void Enter() { }
    public virtual void Leave() { }
    public virtual void Detach() { }
    public virtual void PositionControls() { }
    public virtual void SyncFocus(string? key) { }
    public virtual void SubmitField() { }

    protected const float CardInset = 12, ButtonHeight = 32;

    protected void Header(Graphics g)
    {
        var back = new RectangleF(Panel.Pad, Panel.Pad - 2, Panel.ButtonSize, Panel.ButtonSize);
        Host.Clickable(g, back, () => Host.GoBack(), 6, "back");
        var cx = back.X + back.Width / 2;
        var cy = back.Y + back.Height / 2;
        using var pen = new Pen(Host.Fore, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLines(pen, [new PointF(cx + 3, cy - 6), new PointF(cx - 3, cy), new PointF(cx + 3, cy + 6)]);
        Host.Write(g, Title, Host.TitleFont, Host.Fore, Panel.Pad + 36, Panel.Pad + 5, Panel.Inner - 36);
    }

    protected void DrawCard(Graphics g, RectangleF area)
    {
        using var path = Panel.Round(area, 8);
        using var brush = new SolidBrush(Host.Card);
        g.FillPath(brush, path);
    }

    protected void DrawFieldFrame(Graphics g, RectangleF area)
    {
        using (var path = Panel.Round(area, 6))
        using (var brush = new SolidBrush(Host.Back))
            g.FillPath(brush, path);
        using (var path = Panel.Round(RectangleF.Inflate(area, -0.5f, -0.5f), 5.5f))
        using (var pen = new Pen(Host.Border))
            g.DrawPath(pen, path);
    }

    protected void PlaceField(TextBox box, RectangleF frame)
    {
        box.BackColor = Host.Back;
        box.ForeColor = Host.Fore;
        box.Font = Host.BodyFont;
        // Só a altura da linha do texto, centralizada na moldura: o TextBox maior desenha o texto no topo.
        var height = TextRenderer.MeasureText("X", box.Font, new Size(100, 100),
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Height;
        var top = Host.Px(frame.Y) + (Host.Px(frame.Bottom) - Host.Px(frame.Y) - height) / 2;
        var bounds = new Rectangle(
            Host.Px(frame.X + 9),
            top,
            Math.Max(1, Host.Px(frame.Width - 18)),
            Math.Max(1, height));
        if (box.Bounds != bounds) box.Bounds = bounds;
    }
}

sealed class LoginScreen : PanelScreen
{
    const string Sub1 = "A janela anônima evita entrar na conta que já está em uso.";
    const string Sub2 = "Ele aparece na página no final do login.";

    sealed record Metrics(
        RectangleF Card1, float Title1Y, float Sub1Y, float Sub1H, RectangleF Open, RectangleF Copy,
        RectangleF Card2, float Title2Y, float Sub2Y, float Sub2H, RectangleF CodeFrame, RectangleF Submit,
        float StatusY, float StatusH, RectangleF Retry, bool RetryVisible, float Height);

    readonly Account? account;
    readonly TextBox code = new();
    LoginProcess? process;
    Metrics? metrics;
    string status = "Preparando o link…";
    bool statusError;
    bool active;
    bool cancelled;
    int generation;

    public LoginScreen(Panel host, Account? account) : base(host) => this.account = account;

    public override string Title => account is null ? "Adicionar conta" : $"Entrar de novo: {account.Name}";
    public override bool KeepsOpen => true;
    public override bool HasNativeFocus => NativeFocus && CodeEnabled;

    string Title1 => account is null ? "Entre na outra conta" : $"Entre como {account.Email}";
    bool LinkReady => active && process?.Link is not null;
    bool CodeEnabled => active && process is { WaitingForCode: true };
    bool CanSubmit => CodeEnabled && code.Text.Trim().Length > 0;

    public override void Attach()
    {
        code.BorderStyle = BorderStyle.None;
        code.AutoSize = false;
        code.AccessibleName = "Código do login";
        code.TextChanged += OnCodeChanged;
        code.GotFocus += (_, _) =>
        {
            NativeFocus = true;
            Host.NoteFieldFocus("code");
        };
        code.LostFocus += (_, _) => NativeFocus = false;
        Host.Controls.Add(code);
    }

    public override void Detach()
    {
        code.TextChanged -= OnCodeChanged;
        Host.Controls.Remove(code);
        code.Dispose();
    }

    void OnCodeChanged(object? sender, EventArgs e)
    {
        if (Host.Visible && ReferenceEquals(Host.ActiveScreen, this)) Host.RefreshScreen();
    }

    public override void Enter() => Start();

    Metrics Build(Graphics g)
    {
        var cardX = Panel.Pad;
        var cardW = Panel.Inner;
        var innerX = cardX + CardInset;
        var innerW = cardW - 2 * CardInset;
        var y = Panel.Pad + 34;

        var title1H = Host.TextHeight(g, Title1, Host.NameFont, innerW, false);
        var sub1H = Host.TextHeight(g, Sub1, Host.SmallFont, innerW, true);
        var card1H = CardInset + title1H + 4 + sub1H + 10 + ButtonHeight + CardInset;
        var card1 = new RectangleF(cardX, y, cardW, card1H);
        var row1Y = y + CardInset + title1H + 4 + sub1H + 10;
        const float gap = 8, copyW = 100;
        var open = new RectangleF(innerX, row1Y, innerW - gap - copyW, ButtonHeight);
        var copy = new RectangleF(open.Right + gap, row1Y, copyW, ButtonHeight);

        var y2 = card1.Bottom + 10;
        const string title2 = "Cole o código";
        var title2H = Host.TextHeight(g, title2, Host.NameFont, innerW, false);
        var sub2H = Host.TextHeight(g, Sub2, Host.SmallFont, innerW, true);
        var row2Y = y2 + CardInset + title2H + 4 + sub2H + 8;
        const float submitW = 80;
        var codeFrame = new RectangleF(innerX, row2Y, innerW - gap - submitW, ButtonHeight);
        var submit = new RectangleF(codeFrame.Right + gap, row2Y, submitW, ButtonHeight);
        var card2H = CardInset + title2H + 4 + sub2H + 8 + ButtonHeight + CardInset;
        var card2 = new RectangleF(cardX, y2, cardW, card2H);

        var statusY = card2.Bottom;
        var statusH = 0f;
        if (status.Length > 0)
        {
            statusY += 8;
            statusH = Host.TextHeight(g, status, Host.SmallFont, Panel.Inner - 8, true);
        }
        var retryVisible = !active && statusError;
        var retryY = statusY + statusH + 8;
        var retry = new RectangleF(Panel.Pad + 4, retryY, 132, ButtonHeight);
        var height = (retryVisible ? retry.Bottom : statusH > 0 ? statusY + statusH : card2.Bottom) + Panel.Pad;

        return new Metrics(
            card1, y + CardInset, y + CardInset + title1H + 4, sub1H, open, copy,
            card2, y2 + CardInset, y2 + CardInset + title2H + 4, sub2H, codeFrame, submit,
            statusY, statusH, retry, retryVisible, height);
    }

    public override float ContentHeight(Graphics g)
    {
        metrics = Build(g);
        return metrics.Height;
    }

    public override void Render(Graphics g)
    {
        var m = metrics ??= Build(g);
        Header(g);

        DrawCard(g, m.Card1);
        var innerX = m.Card1.X + CardInset;
        var innerW = m.Card1.Width - 2 * CardInset;
        Host.Write(g, Title1, Host.NameFont, Host.Fore, innerX, m.Title1Y, innerW);
        Host.DrawWrapped(g, Sub1, Host.SmallFont, Host.Muted, innerX, m.Sub1Y, innerW);
        var linkReady = LinkReady;
        Host.Button(g, m.Open, "Abrir janela anônima", "open", linkReady, linkReady ? OpenLink : null, ButtonKind.Primary);
        Host.Button(g, m.Copy, "Copiar link", "copy", linkReady, linkReady ? CopyLink : null, ButtonKind.Secondary);

        DrawCard(g, m.Card2);
        Host.Write(g, "Cole o código", Host.NameFont, Host.Fore, innerX, m.Title2Y, innerW);
        Host.DrawWrapped(g, Sub2, Host.SmallFont, Host.Muted, innerX, m.Sub2Y, innerW);
        DrawFieldFrame(g, m.CodeFrame);
        if (CodeEnabled) Host.Clickable(g, m.CodeFrame, () => Host.FocusControl("code", false), 6, "code", fillHover: false);
        Host.Button(g, m.Submit, "Entrar", "submit", CanSubmit, CanSubmit ? Submit : null, ButtonKind.Secondary);

        if (m.StatusH > 0)
            Host.DrawWrapped(g, status, Host.SmallFont, statusError ? Host.Error : Host.Muted,
                Panel.Pad + 4, m.StatusY, Panel.Inner - 8);
        if (m.RetryVisible)
            Host.Button(g, m.Retry, "Tentar de novo", "retry", true, Start, ButtonKind.Accent);
    }

    public override void PositionControls()
    {
        if (metrics is null)
        {
            using var g = Host.CreateGraphics();
            metrics = Build(g);
        }
        var enabled = CodeEnabled;
        if (code.Enabled != enabled)
        {
            code.Enabled = enabled;
            if (!enabled && NativeFocus)
            {
                NativeFocus = false;
                if (Host.ActiveControl == code) Host.ActiveControl = null;
            }
        }
        PlaceField(code, metrics.CodeFrame);
    }

    public override void SyncFocus(string? key)
    {
        if (key == "code" && code.Enabled)
        {
            NativeFocus = true;
            if (Host.ActiveControl != code) Host.ActiveControl = code;
            code.Focus();
            return;
        }
        NativeFocus = false;
        if (Host.ActiveControl == code) Host.ActiveControl = null;
    }

    public override void SubmitField() => Submit();

    void Start()
    {
        if (active) return;
        if (process is { } old)
        {
            old.Cancel();
            old.Dispose();
            process = null;
        }
        cancelled = false;
        code.Clear();
        SetStatus("Preparando o link…", false);
        generation++;
        var gen = generation;
        try
        {
            var current = process = CSwap.StartLogin(account?.Number);
            active = true;
            current.Changed += () => Host.BeginInvoke(() =>
            {
                if (cancelled || generation != gen || !ReferenceEquals(process, current)) return;
                OnOutput(current);
            });
            _ = WatchAsync(current, gen);
            OnOutput(current);
        }
        catch (Exception e)
        {
            if (cancelled) return;
            active = false;
            SetStatus(e.Message, true);
        }
        Host.RefreshScreen();
    }

    async Task WatchAsync(LoginProcess current, int gen)
    {
        string? error;
        try { error = await current.WaitAsync().ConfigureAwait(false); }
        catch (Exception e) { error = e.Message; }
        try
        {
            Host.BeginInvoke(() => OnFinished(current, gen, error));
        }
        catch (Exception) when (Host.IsDisposed) { }
        catch (InvalidOperationException) { }
    }

    void OnFinished(LoginProcess current, int gen, string? error)
    {
        if (cancelled || generation != gen || !ReferenceEquals(process, current)) return;
        active = false;
        if (error is null)
        {
            var added = account is null;
            code.Clear();
            Host.ReturnToList();
            _ = Host.App.CompleteLoginAsync(added);
            return;
        }
        SetStatus(error, true);
        Host.RefreshScreen();
    }

    void OnOutput(LoginProcess current)
    {
        var wasWaiting = current.WaitingForCode;
        if (current.CodeRejected)
        {
            current.WaitingForCode = true;
            SetStatus("O código está incompleto. Copie tudo, inclusive o # do meio.", true);
        }
        else if (current is { Link: not null, WaitingForCode: false, CodeSent: false })
        {
            current.WaitingForCode = true;
            SetStatus("", false);
        }
        Host.RefreshScreen();
        if (wasWaiting || !current.WaitingForCode) return;
        Host.FocusControl("code", false);
        code.SelectAll();
    }

    void Submit()
    {
        if (process is not { } current || !CodeEnabled) return;
        var text = code.Text.Trim();
        if (text.Length == 0) return;
        current.Send(text);
        SetStatus("Confirmando o login…", false);
        Host.RefreshScreen();
    }

    void OpenLink()
    {
        if (process?.Link is not { } link) return;
        if (!PrivateBrowser.Open(link))
            SetStatus("Não consegui abrir uma janela anônima. Copie o link e abra-o em uma.", true);
        Host.RefreshScreen();
    }

    void CopyLink()
    {
        if (process?.Link is not { } link) return;
        if (Panel.TryClipboardWrite(link)) SetStatus("Link copiado.", false);
        else SetStatus("Não consegui copiar. Tente de novo.", true);
        Host.RefreshScreen();
    }

    void SetStatus(string text, bool error) => (status, statusError) = (text, error);

    public override void Leave()
    {
        cancelled = true;
        generation++;
        NativeFocus = false;
        code.Clear();
        if (process is { } current)
        {
            // Sempre chama Cancel, mesmo com o processo já encerrado.
            current.Cancel();
            current.Dispose();
            process = null;
        }
        active = false;
    }
}

sealed class RenameScreen : PanelScreen
{
    sealed record Metrics(RectangleF Card, RectangleF Field, float HelperY, float HelperH,
        RectangleF Save, RectangleF Cancel, float Height);

    readonly Account account;
    readonly TextBox name = new();
    Metrics? metrics;

    public RenameScreen(Panel host, Account account) : base(host) => this.account = account;

    public override string Title => "Renomear";

    public override void Attach()
    {
        name.BorderStyle = BorderStyle.None;
        name.AutoSize = false;
        name.MaxLength = 40;
        name.AccessibleName = "Nome da conta";
        name.Text = !string.IsNullOrEmpty(account.Nickname) ? account.Nickname : account.Alias ?? "";
        name.TextChanged += (_, _) => { if (Host.Visible) Host.Invalidate(); };
        name.GotFocus += (_, _) =>
        {
            NativeFocus = true;
            Host.NoteFieldFocus("name");
        };
        name.LostFocus += (_, _) => NativeFocus = false;
        Host.Controls.Add(name);
    }

    public override void Detach()
    {
        Host.Controls.Remove(name);
        name.Dispose();
    }

    public override void Enter() => Host.FocusControl("name", false);

    Metrics Build(Graphics g)
    {
        const string helper = "Deixe em branco para usar o e-mail.";
        var cardX = Panel.Pad;
        var cardW = Panel.Inner;
        var innerX = cardX + CardInset;
        var innerW = cardW - 2 * CardInset;
        var y = Panel.Pad + 34;
        var field = new RectangleF(innerX, y + CardInset, innerW, ButtonHeight);
        var helperY = field.Bottom + 8;
        var helperH = Host.TextHeight(g, helper, Host.SmallFont, innerW, true);
        var buttonsY = helperY + helperH + 12;
        const float gap = 8;
        var buttonW = (innerW - gap) / 2;
        var save = new RectangleF(innerX, buttonsY, buttonW, ButtonHeight);
        var cancel = new RectangleF(save.Right + gap, buttonsY, buttonW, ButtonHeight);
        var card = new RectangleF(cardX, y, cardW, save.Bottom + CardInset - y);
        var height = card.Bottom + Panel.Pad;
        return new Metrics(card, field, helperY, helperH, save, cancel, height);
    }

    public override float ContentHeight(Graphics g)
    {
        metrics = Build(g);
        return metrics.Height;
    }

    public override void Render(Graphics g)
    {
        var m = metrics ??= Build(g);
        Header(g);
        DrawCard(g, m.Card);
        DrawFieldFrame(g, m.Field);
        Host.Clickable(g, m.Field, () => Host.FocusControl("name", false), 6, "name", fillHover: false);
        Host.DrawWrapped(g, "Deixe em branco para usar o e-mail.", Host.SmallFont, Host.Muted,
            m.Field.X, m.HelperY, m.Field.Width);
        Host.Button(g, m.Save, "Salvar", "save", true, Save, ButtonKind.Primary);
        Host.Button(g, m.Cancel, "Cancelar", "cancel", true, () => Host.ReturnToList(), ButtonKind.Secondary);
    }

    public override void PositionControls()
    {
        if (metrics is null)
        {
            using var g = Host.CreateGraphics();
            metrics = Build(g);
        }
        PlaceField(name, metrics.Field);
    }

    public override void SyncFocus(string? key)
    {
        if (key == "name")
        {
            NativeFocus = true;
            if (Host.ActiveControl != name) Host.ActiveControl = name;
            name.Focus();
            name.SelectAll();
            return;
        }
        NativeFocus = false;
        if (Host.ActiveControl == name) Host.ActiveControl = null;
    }

    public override void SubmitField() => Save();

    void Save()
    {
        var value = name.Text.Trim();
        Host.ReturnToList();
        Host.App.SaveNickname(account, value);
    }

    public override void Leave()
    {
        NativeFocus = false;
        name.Clear();
    }
}

sealed class RemoveScreen : PanelScreen
{
    sealed record Metrics(RectangleF Card, float TextY, float TextH, RectangleF Cancel, RectangleF Remove, float Height);

    readonly Account account;
    readonly string text;
    Metrics? metrics;

    public RemoveScreen(Panel host, Account account) : base(host)
    {
        this.account = account;
        text = $"Remover {account.Name}?\n\nO login salvo desta conta será apagado e, se houver, a janela separada dela no Claude Desktop. "
            + (account.Active ? "O Claude Code continua logado nela." : "Para usá-la de novo, será preciso entrar outra vez.");
    }

    public override string Title => "Remover conta";

    public override void Enter() => Host.FocusControl("cancel", true);

    Metrics Build(Graphics g)
    {
        var cardX = Panel.Pad;
        var cardW = Panel.Inner;
        var innerX = cardX + CardInset;
        var innerW = cardW - 2 * CardInset;
        var y = Panel.Pad + 34;
        var textH = Host.TextHeight(g, text, Host.SmallFont, innerW, true);
        var card = new RectangleF(cardX, y, cardW, CardInset + textH + CardInset);
        var buttonsY = card.Bottom + 12;
        const float gap = 8;
        var buttonW = (innerW - gap) / 2;
        var cancel = new RectangleF(innerX, buttonsY, buttonW, ButtonHeight);
        var remove = new RectangleF(cancel.Right + gap, buttonsY, buttonW, ButtonHeight);
        var height = remove.Bottom + Panel.Pad;
        return new Metrics(card, card.Y + CardInset, textH, cancel, remove, height);
    }

    public override float ContentHeight(Graphics g)
    {
        metrics = Build(g);
        return metrics.Height;
    }

    public override void Render(Graphics g)
    {
        var m = metrics ??= Build(g);
        Header(g);
        DrawCard(g, m.Card);
        Host.DrawWrapped(g, text, Host.SmallFont, Host.Fore, m.Card.X + CardInset, m.TextY, m.Card.Width - 2 * CardInset);
        Host.Button(g, m.Cancel, "Cancelar", "cancel", true, () => Host.ReturnToList(), ButtonKind.Secondary);
        Host.Button(g, m.Remove, "Remover conta", "remove", true, Confirm, ButtonKind.Danger);
    }

    void Confirm()
    {
        Host.ReturnToList();
        _ = Host.App.RemoveAccountAsync(account);
    }
}

/// Primeira vez de "Abrir no Desktop": pergunta se a conta é a do Claude Desktop normal.
sealed class DesktopChoiceScreen : PanelScreen
{
    internal const string QuestionText = "Esta conta já está no seu Claude Desktop?";
    internal const string DetailText = "As outras contas abrem em uma janela separada, com login e lista de conversas próprios.";
    internal const string YesLabel = "Sim, abrir o normal";
    internal const string NoLabel = "Não, janela separada";

    sealed record Metrics(RectangleF Card, float QuestionY, float QuestionH, float DetailY, float DetailH,
        RectangleF Yes, RectangleF No, float Height);

    readonly Account account;
    Metrics? metrics;

    public DesktopChoiceScreen(Panel host, Account account) : base(host) => this.account = account;

    public override string Title => "Abrir no Desktop";

    public override void Enter() => Host.FocusControl("nao", true);

    Metrics Build(Graphics g)
    {
        var cardX = Panel.Pad;
        var cardW = Panel.Inner;
        var innerX = cardX + CardInset;
        var innerW = cardW - 2 * CardInset;
        var y = Panel.Pad + 34;
        var questionH = Host.TextHeight(g, QuestionText, Host.NameFont, innerW, true);
        var detailY = y + CardInset + questionH + 6;
        var detailH = Host.TextHeight(g, DetailText, Host.SmallFont, innerW, true);
        var card = new RectangleF(cardX, y, cardW, CardInset + questionH + 6 + detailH + CardInset);
        var buttonsY = card.Bottom + 12;
        const float gap = 8;
        var buttonW = (innerW - gap) / 2;
        var yes = new RectangleF(innerX, buttonsY, buttonW, ButtonHeight);
        var no = new RectangleF(yes.Right + gap, buttonsY, buttonW, ButtonHeight);
        var height = yes.Bottom + Panel.Pad;
        return new Metrics(card, y + CardInset, questionH, detailY, detailH, yes, no, height);
    }

    public override float ContentHeight(Graphics g)
    {
        metrics = Build(g);
        return metrics.Height;
    }

    public override void Render(Graphics g)
    {
        var m = metrics ??= Build(g);
        Header(g);
        DrawCard(g, m.Card);
        var innerX = m.Card.X + CardInset;
        var innerW = m.Card.Width - 2 * CardInset;
        Host.DrawWrapped(g, QuestionText, Host.NameFont, Host.Fore, innerX, m.QuestionY, innerW);
        Host.DrawWrapped(g, DetailText, Host.SmallFont, Host.Muted, innerX, m.DetailY, innerW);
        Host.Button(g, m.Yes, YesLabel, "sim", true, () => Choose(true), ButtonKind.Primary);
        Host.Button(g, m.No, NoLabel, "nao", true, () => Choose(false), ButtonKind.Secondary);
    }

    void Choose(bool normal)
    {
        Host.ReturnToList();
        Host.App.OpenDesktopChoice(account, normal);
    }
}
