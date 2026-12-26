using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace TrocaConta;

// Só os campos de `cswap list --json` que o app mostra.
record AccountList(List<Account> Accounts);
record Account(int Number, string Email, bool Active, string UsageStatus,
    Usage? Usage, Usage? LastGoodUsage, string? Alias, Plan? Plan, string? UsageError)
{
    public string Name => string.IsNullOrEmpty(Alias) ? Email : Alias;
    public Usage? Shown => Usage ?? LastGoodUsage;
    public bool IsStale => Usage is null && LastGoodUsage is not null;
    public bool NeedsLogin => UsageStatus is "relogin_required" or "no_credentials";
    public string StatusText => UsageStatus switch
    {
        "relogin_required" => "O login expirou. Clique para entrar de novo.",
        "no_credentials" => "Sem login salvo. Clique para entrar.",
        "token_expired" => "Token expirado; o cswap vai renová-lo.",
        "api_key" => "Chave de API: sem limites de assinatura.",
        "foreign_credential" => "O login ativo é de outra conta. Troque de novo.",
        _ => UsageError is null ? "Uso indisponível no momento." : $"Uso indisponível ({UsageError}).",
    };
}
record Plan(string? Label);
record Usage(Window? FiveHour, Window? SevenDay, List<Window>? Scoped);
record Window(double? Pct, DateTimeOffset? ResetsAt, string? Name)
{
    // Depois do reset, a porcentagem lida é da janela que já acabou.
    public bool HasReset => ResetsAt <= DateTimeOffset.Now;
    public double? CurrentPct => HasReset ? null : Pct;
}
record SwitchResult(bool Switched, string? Message);
record ErrorEnvelope(ErrorDetail? Error);
record ErrorDetail(string? Message);

class CSwapException(string message) : Exception(message);

/// Executa o `cswap`. O app nunca lê nem grava tokens: isso é trabalho dele.
static class CSwap
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string? Locate()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        return path.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Prepend(Path.Combine(home, ".local", "bin"))
            .Select(dir => Path.Combine(dir.Trim('"', ' '), "cswap.exe"))
            .FirstOrDefault(File.Exists);
    }

    public static async Task<List<Account>> ListAsync()
    {
        var (code, output, error) = await RunAsync("list", "--json");
        if (code != 0) throw new CSwapException(ErrorText(output, error, code));
        return Parse<AccountList>(output).Accounts;
    }

    public static async Task<SwitchResult> SwitchAsync(int number)
    {
        var (code, output, error) = await RunAsync("switch", number.ToString(), "--json");
        if (code != 0) throw new CSwapException(ErrorText(output, error, code));
        return Parse<SwitchResult>(output);
    }

    /// Uma verificação da troca automática. Códigos: 0 trocou, 1 erro, 2 nada a fazer, 3 sem conta livre.
    public static async Task AutoOnceAsync()
    {
        var (code, output, error) = await RunAsync("auto", "--once", "--json");
        if (code is not (0 or 2 or 3)) throw new CSwapException("Troca automática: " + ErrorText(output, error, code));
    }

    /// Abre a janela do Claude Desktop desta conta (ou a traz para a frente).
    /// Devolve um aviso para mostrar, ou null se não há nada a dizer.
    public static async Task<string?> OpenDesktopAsync(Account account)
    {
        var (code, output, error) = await RunAsync("desktop", account.Number.ToString());
        // Este comando não tem --json: os casos conhecidos são reconhecidos pelo texto.
        if (code != 0)
            throw new CSwapException(output.Contains("did not use the folder")
                ? "Esta versão do Claude Desktop não aceita janelas separadas por conta."
                : error.Contains("no launcher at")
                ? "Claude Desktop não encontrado em %LOCALAPPDATA%\\AnthropicClaude. A versão MSIX não é compatível."
                : ErrorText(output, error, code));
        if (output.Contains("Sign in there as"))
            return $"Entre nessa janela como {account.Email}. Prefira e-mail e a opção \"Log in with code\".";
        if (output.Contains("Last signed in as"))
            return $"O último login nessa janela foi de outra conta, não de {account.Email}.";
        return null;
    }

    /// Abre um terminal com `cswap login`, onde se cola o código do navegador.
    public static Process? OpenLogin(int? number)
    {
        var exe = Locate() ?? throw NotInstalled();
        var info = new ProcessStartInfo("cmd.exe") { UseShellExecute = false };
        info.Arguments = $"/c \"\"{exe}\" login {number} & pause\"";
        CleanEnvironment(info);
        return Process.Start(info);
    }

    static async Task<(int Code, string Output, string Error)> RunAsync(params string[] args)
    {
        var info = new ProcessStartInfo(Locate() ?? throw NotInstalled(), args)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        CleanEnvironment(info);
        info.Environment["NO_COLOR"] = "1";
        info.Environment["PYTHONIOENCODING"] = "utf-8";

        using var process = Process.Start(info)!;
        process.StandardInput.Close();
        // As duas saídas são lidas juntas para uma não travar a outra.
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw new CSwapException("O cswap demorou demais para responder.");
        }
        return (process.ExitCode, await output, await error);
    }

    // Variáveis CLAUDE_*/ANTHROPIC_* herdadas apontariam o cswap para outro perfil.
    static void CleanEnvironment(ProcessStartInfo info)
    {
        foreach (var key in info.Environment.Keys.ToList())
            if (key.StartsWith("CLAUDE", StringComparison.OrdinalIgnoreCase) ||
                key.StartsWith("ANTHROPIC", StringComparison.OrdinalIgnoreCase))
                info.Environment.Remove(key);
    }

    static T Parse<T>(string json)
    {
        try { return JsonSerializer.Deserialize<T>(json, Json) ?? throw new JsonException(); }
        catch (JsonException) { throw new CSwapException("Não entendi a resposta do cswap."); }
    }

    static string ErrorText(string output, string error, int code)
    {
        try
        {
            if (JsonSerializer.Deserialize<ErrorEnvelope>(output, Json)?.Error?.Message is { } message) return message;
        }
        catch (JsonException) { }
        return string.IsNullOrWhiteSpace(error) ? $"O cswap terminou com o código {code}." : error.Trim();
    }

    static CSwapException NotInstalled() =>
        new("cswap não encontrado. No PowerShell: uv tool install claude-swap");
}
