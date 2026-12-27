using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ClaudeSwitch;

// Só os campos de `cswap list --json` que o app mostra.
record AccountList(List<Account> Accounts);
record Account(int Number, string Email, bool Active, string UsageStatus,
    Usage? Usage, Usage? LastGoodUsage, string? Alias, Plan? Plan, string? UsageError,
    string? OrganizationName = null, string? OrganizationUuid = null)
{
    /// Nome escolhido no app; fica só neste computador.
    public string? Nickname { get; init; }
    /// O mesmo e-mail aparece em mais de uma conta; o nome padrão ganha a organização.
    public bool RepeatedEmail { get; init; }
    public string OrganizationLabel => string.IsNullOrWhiteSpace(OrganizationName) ? "pessoal" : OrganizationName;
    public string Name => !string.IsNullOrEmpty(Nickname) ? Nickname
        : !string.IsNullOrEmpty(Alias) ? Alias
        : RepeatedEmail ? $"{Email} ({OrganizationLabel})"
        : Email;
    public Usage? Shown => Usage ?? LastGoodUsage;
    public bool IsStale => Usage is null && LastGoodUsage is not null;
    public bool NeedsLogin => UsageStatus is "relogin_required" or "no_credentials";
    public bool ForeignCredential => UsageStatus is "foreign_credential";
    public string StatusText => UsageStatus switch
    {
        "relogin_required" => "O login expirou.",
        "no_credentials" => "Sem login salvo.",
        "token_expired" => "Token expirado; o cswap vai renová-lo.",
        "api_key" => "Chave de API: sem limites de assinatura.",
        "foreign_credential" => "O login em uso é de outra conta.",
        _ => UsageError is null ? "Uso indisponível no momento." : $"Uso indisponível ({UsageError}).",
    };
}
record Plan(string? Label);
record Usage(Window? FiveHour, Window? SevenDay, List<Window>? Scoped, Spend? Spend = null, Rejected? Rejected = null);
record Window(double? Pct, DateTimeOffset? ResetsAt, string? Name)
{
    // Depois do reset, a porcentagem lida é da janela que já acabou.
    public bool HasReset => ResetsAt <= DateTimeOffset.Now;
    public double? CurrentPct => HasReset ? null : Pct;
}
record Spend(double? Used, double? Limit, double? Pct, string? Currency, DateTimeOffset? ResetsAt)
{
    public bool HasReset => ResetsAt <= DateTimeOffset.Now;
    public double? CurrentPct => HasReset ? null : Pct;
}
record Rejected(double? RetryAfterS, DateTimeOffset? ResetsAt)
{
    /// Quando a leitura foi feita; `retryAfterS` é relativo a ela.
    public DateTimeOffset? ObservedAt { get; init; }
    public DateTimeOffset? ReleaseAt =>
        ResetsAt ?? (RetryAfterS is { } seconds ? (ObservedAt ?? DateTimeOffset.Now).AddSeconds(seconds) : null);
}
record SwitchResult(bool Switched, string? Message);
record ErrorEnvelope(ErrorDetail? Error);
record ErrorDetail(string? Message);

class CSwapException(string message) : Exception(message);

/// Executa o `cswap`. O app nunca lê nem grava tokens: isso é trabalho dele.
static class CSwap
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// O programa de teste aponta para um `cswap` falso; em uso normal fica nulo e vale o Locate().
    internal static string? ExecutablePath { get; set; }

    /// O programa de teste troca para provar em que thread o processo nasce.
    internal static Func<ProcessStartInfo, Process> StartProcess { get; set; } = static info => Process.Start(info)!;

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
        var accounts = Parse<AccountList>(output).Accounts;
        var repeated = accounts.GroupBy(a => a.Email)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToHashSet();
        var observedAt = DateTimeOffset.Now;
        return [.. accounts.Select(a => a with
        {
            RepeatedEmail = repeated.Contains(a.Email),
            Usage = ObservedAt(a.Usage, observedAt),
            LastGoodUsage = ObservedAt(a.LastGoodUsage, observedAt),
        })];
    }

    // Ancora o `retryAfterS` de `rejected` no momento da leitura.
    static Usage? ObservedAt(Usage? usage, DateTimeOffset at) =>
        usage?.Rejected is { } rejected ? usage with { Rejected = rejected with { ObservedAt = at } } : usage;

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
        if (code is not (0 or 2 or 3)) throw new CSwapException(AutoErrorText(output, error, code));
    }

    /// Mensagem do último evento `error` do JSONL do `auto`, ou null se não houver.
    public static string? AutoErrorMessage(string output)
    {
        string? message = null;
        foreach (var line in output.Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            try
            {
                using var doc = JsonDocument.Parse(line);
                var root = doc.RootElement;
                if (root.ValueKind == JsonValueKind.Object &&
                    root.TryGetProperty("event", out var ev) && ev.ValueKind == JsonValueKind.String &&
                    ev.GetString() == "error" &&
                    root.TryGetProperty("message", out var msg) && msg.ValueKind == JsonValueKind.String)
                    message = msg.GetString();
            }
            catch (JsonException) { }
        }
        return message;
    }

    public static string AutoErrorText(string output, string error, int code) =>
        "Troca automática: " + (AutoErrorMessage(output) ?? ErrorText(output, error, code));

    /// Salva a conta em que o Claude Code está logado agora.
    public static async Task AddCurrentAsync()
    {
        var (code, output, error) = await RunAsync("add");
        if (code != 0)
            throw new CSwapException(error.Contains("No active Claude account")
                ? "O Claude Code não está logado em nenhuma conta. Use \"Adicionar outra conta\"."
                : ErrorText(output, error, code));
    }

    public static async Task RemoveAsync(int number)
    {
        var (code, output, error) = await RunAsync("remove", number.ToString(), "--yes");
        if (code == 0) return;
        if (output.Contains("A Claude Desktop window is open") || error.Contains("A Claude Desktop window is open"))
            throw new CSwapException("Feche a janela do Claude Desktop desta conta (File > Exit) e tente de novo.");
        throw new CSwapException(ErrorText(output, error, code));
    }

    /// Inicia `cswap login`. A entrada fica aberta para receber o código.
    public static LoginProcess StartLogin(int? number) =>
        new(StartProcess(StartInfo(number is null ? ["login"] : ["login", number.Value.ToString()])));

    internal static async Task<(int Code, string Output, string Error)> RunAsync(params string[] args)
    {
        // Criar o processo pode travar dezenas de ms; fica fora da thread da tela.
        var (process, output, error) = await Task.Run(() =>
        {
            var started = StartProcess(StartInfo(args));
            started.StandardInput.Close();
            // As duas saídas são lidas juntas para uma não travar a outra.
            return (started, started.StandardOutput.ReadToEndAsync(), started.StandardError.ReadToEndAsync());
        });
        using (process)
        {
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
    }

    static ProcessStartInfo StartInfo(string[] args)
    {
        var info = new ProcessStartInfo(ExecutablePath ?? Locate() ?? throw NotInstalled(), args)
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
        info.Environment["PYTHONUNBUFFERED"] = "1";
        // O instalador do Claude Code também usa esta pasta, que pode não estar no PATH.
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        info.Environment["PATH"] = $"{Path.Combine(home, ".local", "bin")};{Environment.GetEnvironmentVariable("PATH")}";
        return info;
    }

    // Variáveis CLAUDE_*/ANTHROPIC_* herdadas apontariam o cswap (ou o Desktop) para outro perfil.
    internal static void CleanEnvironment(ProcessStartInfo info)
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

    internal static string ErrorText(string output, string error, int code)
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

/// Um `cswap login` em andamento. O `claude` que ele chama escreve o link e espera o código na entrada.
sealed partial class LoginProcess : IDisposable
{
    /// O programa de teste troca para simular a falha do Job Object.
    internal static Func<Process, IntPtr> AttachJob { get; set; } = AttachToJob;

    readonly Process process;
    readonly StringBuilder output = new();
    readonly Task readers;
    IntPtr job;
    int sentAt;

    public event Action? Changed;
    public string? Link { get; private set; }
    public bool WaitingForCode { get; set; }
    public bool CodeSent => sentAt > 0;

    /// O último código enviado estava incompleto, e o `claude` espera outro.
    public bool CodeRejected
    {
        get
        {
            if (WaitingForCode || !CodeSent) return false;
            lock (output) return output.ToString(sentAt, output.Length - sentAt).Contains("look like the full code");
        }
    }

    public LoginProcess(Process process)
    {
        this.process = process;
        try { job = AttachJob(process); }
        catch (Exception) { job = IntPtr.Zero; } // Sem o job o login funciona; só não cai junto com o app.
        readers = Task.WhenAll(ReadAsync(process.StandardOutput), ReadAsync(process.StandardError));
    }

    // Lê por blocos: o pedido do código não termina em quebra de linha.
    async Task ReadAsync(StreamReader reader)
    {
        var buffer = new char[4096];
        int read;
        while ((read = await reader.ReadAsync(buffer).ConfigureAwait(false)) > 0)
        {
            lock (output)
            {
                output.Append(buffer, 0, read);
                // Só um link completo: precisa haver um espaço ou quebra de linha depois dele.
                if (Link is null && LinkPattern().Match(output.ToString()) is { Success: true } match) Link = match.Value;
            }
            Changed?.Invoke();
        }
    }

    public void Send(string code)
    {
        WaitingForCode = false;
        lock (output) sentAt = output.Length;
        try
        {
            process.StandardInput.Write(code + "\n");
            process.StandardInput.Flush();
        }
        catch (IOException) { } // O processo acabou; WaitAsync diz por quê.
    }

    /// Espera o fim. Devolve null se a conta foi salva, ou a mensagem para mostrar.
    public async Task<string?> WaitAsync()
    {
        await process.WaitForExitAsync();
        await readers;
        var text = output.ToString();
        if (process.ExitCode == 0)
        {
            // Entrou na conta que o Claude Code já usa: se ainda não está salva, é só salvar.
            if (text.Contains("Save it with: cswap add"))
            {
                await CSwap.AddCurrentAsync();
                return null;
            }
            return text.Contains("Its login was kept")
                ? "O navegador entrou na conta que já está em uso. Tente de novo pela janela anônima."
                : null;
        }
        if (text.Contains("'claude' was not found")) return "Claude Code não encontrado. Instale-o e tente de novo.";
        if (text.Contains("Another cswap login")) return "Já existe outro login em andamento.";
        if (OtherAccountPattern().Match(text) is { Success: true } other)
            return $"Você entrou como {other.Groups[1].Value}, que é outra conta. Nada mudou.";
        if (text.Contains("sign-in did not complete")) return "O login não foi concluído. O código pode ter expirado; tente de novo.";
        if (text.Contains("Could not clear what an earlier sign-in left behind"))
            return "Um login anterior ficou preso em segundo plano. Reinicie o computador e tente de novo.";
        var error = text.LastIndexOf("Error: ", StringComparison.Ordinal);
        return error >= 0 ? text[(error + 7)..].Trim() : $"O cswap terminou com o código {process.ExitCode}.";
    }

    /// Encerra também o `claude`, que continuaria esperando o código.
    public void Cancel()
    {
        var jobHandle = job;
        if (jobHandle != IntPtr.Zero) TerminateJobObject(jobHandle, 1);
        try { process.Kill(entireProcessTree: true); }
        catch (InvalidOperationException) { }
    }

    public void Dispose()
    {
        var jobHandle = Interlocked.Exchange(ref job, IntPtr.Zero);
        if (jobHandle != IntPtr.Zero) CloseHandle(jobHandle);
        process.Dispose();
    }

    // O Job Object com KILL_ON_JOB_CLOSE: se o app morrer à força, o Windows fecha o handle e cai a árvore toda.
    static IntPtr AttachToJob(Process process)
    {
        var job = CreateJobObject(IntPtr.Zero, null);
        if (job == IntPtr.Zero) return IntPtr.Zero;
        try
        {
            var info = new JobExtendedLimit { Basic = new JobBasicLimit { LimitFlags = JobLimitKillOnClose } };
            if (SetInformationJobObject(job, JobExtendedLimitInfo, ref info, Marshal.SizeOf<JobExtendedLimit>())
                && AssignProcessToJobObject(job, process.Handle))
                return job;
        }
        catch (Exception) { }
        CloseHandle(job);
        return IntPtr.Zero;
    }

    const int JobExtendedLimitInfo = 9;
    const uint JobLimitKillOnClose = 0x2000;

    [StructLayout(LayoutKind.Sequential)]
    struct JobBasicLimit
    {
        public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass, SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct JobExtendedLimit
    {
        public JobBasicLimit Basic;
        public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount,
            ReadTransferCount, WriteTransferCount, OtherTransferCount;
        public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateJobObject(IntPtr attributes, string? name);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetInformationJobObject(IntPtr job, int infoClass, ref JobExtendedLimit info, int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool TerminateJobObject(IntPtr job, uint exitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool CloseHandle(IntPtr handle);

    [GeneratedRegex(@"https://[^\s""'<>\x07\x1b]*oauth/authorize[^\s""'<>\x07\x1b]*(?=[\s\x07\x1b])")]
    private static partial Regex LinkPattern();

    [GeneratedRegex(@"You signed in as (\S+)")]
    private static partial Regex OtherAccountPattern();
}
