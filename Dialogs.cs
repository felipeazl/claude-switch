using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Win32;

namespace TrocaConta;

/// Janela pequena com o tema claro ou escuro do Windows.
class Dialog : Form
{
    protected int ContentWidth => Scaled(380);
    protected readonly bool Dark = Panel.WindowsIsDark();
    protected readonly FlowLayoutPanel Content = new()
    {
        FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true,
    };

    protected Color Muted => Dark ? Color.FromArgb(170, 170, 170) : Color.FromArgb(96, 96, 96);
    protected Color Error => Dark ? Color.FromArgb(255, 140, 110) : Color.FromArgb(178, 40, 20);

    protected Dialog(string title)
    {
        AutoScaleMode = AutoScaleMode.None;
        Font = new Font("Segoe UI", 9.5f);
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        BackColor = Dark ? Color.FromArgb(32, 32, 32) : Color.FromArgb(249, 249, 249);
        ForeColor = Dark ? Color.White : Color.FromArgb(26, 26, 26);
        Content.Padding = new Padding(Scaled(14));
        Controls.Add(Content);
    }

    /// Medida em 96 dpi convertida para a escala da tela.
    protected int Scaled(int size) => size * DeviceDpi / 96;

    protected Label AddLabel(string text, int top = 0)
    {
        var label = new Label { Text = text, AutoSize = true, MaximumSize = new Size(ContentWidth, 0), Margin = new Padding(0, Scaled(top), 0, Scaled(6)) };
        Content.Controls.Add(label);
        return label;
    }

    protected TextBox NewTextBox(int width) => new()
    {
        Width = width, Margin = new Padding(Scaled(3), Scaled(3), Scaled(8), Scaled(3)), BorderStyle = BorderStyle.FixedSingle,
        BackColor = Dark ? Color.FromArgb(45, 45, 45) : Color.White, ForeColor = ForeColor,
    };

    protected Button NewButton(string text, EventHandler click)
    {
        var button = new Button
        {
            Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat, Padding = new Padding(Scaled(4), 0, Scaled(4), 0), Margin = new Padding(Scaled(3), 0, Scaled(5), 0),
            BackColor = Dark ? Color.FromArgb(55, 55, 55) : Color.White,
        };
        button.FlatAppearance.BorderColor = Dark ? Color.FromArgb(90, 90, 90) : Color.FromArgb(200, 200, 200);
        button.Click += click;
        return button;
    }

    protected void AddRow(params Control[] controls)
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        row.Controls.AddRange(controls);
        Content.Controls.Add(row);
    }
}

class RenameDialog : Dialog
{
    readonly TextBox name;
    public string AccountName => name.Text.Trim();

    public RenameDialog(Account account) : base("Nome da conta")
    {
        AddLabel($"Como mostrar {account.Email}? Deixe em branco para usar o e-mail.");
        name = NewTextBox(ContentWidth);
        name.Text = account.Name == account.Email ? "" : account.Name;
        name.MaxLength = 40;
        Content.Controls.Add(name);
        var ok = NewButton("Salvar", (_, _) => DialogResult = DialogResult.OK);
        var cancel = NewButton("Cancelar", (_, _) => DialogResult = DialogResult.Cancel);
        ok.Margin = cancel.Margin = new Padding(Scaled(3), Scaled(8), Scaled(5), 0);
        AddRow(ok, cancel);
        AcceptButton = ok;
        CancelButton = cancel;
    }
}

/// Conduz `cswap login`: mostra o link e entrega o código que a pessoa cola.
class LoginDialog : Dialog
{
    readonly Account? account;
    readonly Button open, copy, submit, retry;
    readonly TextBox code;
    readonly Label status;
    LoginProcess? login;

    /// A conta foi salva; a janela já fechou.
    public event Action? Succeeded;

    public LoginDialog(Account? account) : base(account is null ? "Adicionar conta" : $"Entrar de novo: {account.Name}")
    {
        this.account = account;
        AddLabel(account is null ? "1. Abra o link e entre na conta que quer adicionar." : $"1. Abra o link e entre como {account.Email}.");
        AddLabel("Use a janela anônima: na normal, o navegador pode entrar sozinho na conta que já está em uso.").ForeColor = Muted;
        open = NewButton("Abrir em janela anônima", (_, _) => PrivateBrowser.Open(login!.Link!));
        copy = NewButton("Copiar link", (_, _) => { Clipboard.SetText(login!.Link!); ShowStatus("Link copiado."); });
        AddRow(open, copy);
        AddLabel("2. Cole aqui o código que a página mostrar no final.", 16);
        code = NewTextBox(ContentWidth - Scaled(90));
        code.TextChanged += (_, _) => UpdateControls();
        submit = NewButton("Entrar", (_, _) => Submit());
        AddRow(code, submit);
        status = AddLabel("", 8);
        retry = NewButton("Tentar de novo", (_, _) => Start());
        var cancel = NewButton("Cancelar", (_, _) => Close());
        AddRow(retry, cancel);
        AcceptButton = submit;
        CancelButton = cancel;
        Shown += (_, _) => Start();
    }

    async void Start()
    {
        code.Clear();
        ShowStatus("Preparando o link…");
        try
        {
            using var current = login = CSwap.StartLogin(account?.Number);
            // O evento vem de outra thread, e a janela pode já ter fechado.
            var screen = SynchronizationContext.Current!;
            current.Changed += () => screen.Post(_ => { if (login == current && !IsDisposed) OnOutput(current); }, null);
            OnOutput(current);
            var error = await current.WaitAsync();
            if (IsDisposed) return;
            if (error is null)
            {
                login = null;
                Close();
                Succeeded?.Invoke();
                return;
            }
            ShowStatus(error, true);
        }
        catch (Exception e)
        {
            if (IsDisposed) return;
            ShowStatus(e.Message, true);
        }
        login = null;
        UpdateControls();
    }

    void OnOutput(LoginProcess current)
    {
        var wasWaiting = current.WaitingForCode;
        if (current.CodeRejected)
        {
            current.WaitingForCode = true;
            ShowStatus("O código está incompleto. Copie tudo, inclusive o # do meio.", true);
        }
        else if (current is { Link: not null, WaitingForCode: false, CodeSent: false })
        {
            current.WaitingForCode = true;
            ShowStatus("");
        }
        UpdateControls();
        if (wasWaiting || !current.WaitingForCode) return;
        // Colar um código novo substitui o recusado.
        code.Focus();
        code.SelectAll();
    }

    void Submit()
    {
        if (login is not { WaitingForCode: true } current || code.Text.Trim() == "") return;
        current.Send(code.Text.Trim());
        ShowStatus("Confirmando o login…");
        UpdateControls();
    }

    void ShowStatus(string text, bool error = false)
    {
        status.Text = text;
        status.ForeColor = error ? Error : Muted;
    }

    void UpdateControls()
    {
        open.Enabled = copy.Enabled = login?.Link is not null;
        code.Enabled = login is { WaitingForCode: true };
        submit.Enabled = code.Enabled && code.Text.Trim() != "";
        retry.Visible = login is null;
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        login?.Cancel();
        base.OnFormClosed(e);
    }
}

/// Abre um endereço na janela anônima do navegador padrão, ou na do Edge se não souber como.
static class PrivateBrowser
{
    public static void Open(string url)
    {
        var id = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice",
            "ProgId", null) as string ?? "";
        var (browser, option) = id switch
        {
            _ when id.StartsWith("Chrome") => ("chrome.exe", "--incognito"),
            _ when id.StartsWith("Firefox") => ("firefox.exe", "-private-window"),
            _ when id.StartsWith("Brave") => ("brave.exe", "--incognito"),
            _ => ("msedge.exe", "--inprivate"),
        };
        if (TryStart(browser, option, url) || TryStart("msedge.exe", "--inprivate", url)) return;
        MessageBox.Show("Não consegui abrir uma janela anônima. Copie o link e abra-o em uma.", "Troca Conta");
    }

    static bool TryStart(string browser, string option, string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(browser, $"{option} \"{url}\"") { UseShellExecute = true })?.Dispose();
            return true;
        }
        catch (Win32Exception) { return false; }
    }
}
