using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace ClaudeSwitch;

enum DesktopLauncher
{
    None,
    PerUser,
    Msix,
}

/// Claude Desktop: launcher instalado, pasta de cada conta e abertura das janelas.
static class Desktop
{
    internal const string BackupFolder = ".claude-swap-backup";
    internal const string DesktopFolderName = "desktop";
    internal const string MissingMessage = "Claude Desktop não encontrado.";

    internal static string FirstUseText(Account account) =>
        $"Digite {account.Email} nessa janela e use \"Log in with code\", mesmo se a conta for do Google: o botão do Google e o link do e-mail voltam para o Desktop normal.";

    /// O programa de teste troca os caminhos e o início do processo para não abrir o Desktop real.
    internal static string? LocalAppDataOverride { get; set; }
    internal static string? UserProfileOverride { get; set; }
    internal static Action<ProcessStartInfo> StartProcess { get; set; } = StartReal;

    static string LocalAppData => LocalAppDataOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static string UserProfile => UserProfileOverride ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    internal static string PerUserLauncher(string localAppData) =>
        Path.Combine(localAppData, "AnthropicClaude", "claude.exe");

    internal static string MsixLauncher(string localAppData) =>
        Path.Combine(localAppData, "Microsoft", "WindowsApps", "claude-desktop.exe");

    public static DesktopLauncher Detect() => Detect(LocalAppData);

    internal static DesktopLauncher Detect(string localAppData)
    {
        if (Exists(PerUserLauncher(localAppData))) return DesktopLauncher.PerUser;
        if (Exists(MsixLauncher(localAppData))) return DesktopLauncher.Msix;
        return DesktopLauncher.None;
    }

    // O atalho da MSIX é um reparse point; File.Exists pode não reconhecê-lo em todas as versões.
    internal static bool Exists(string path)
    {
        if (File.Exists(path)) return true;
        try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    internal static string SlugifyEmail(string email)
    {
        var normalized = email.Normalize(NormalizationForm.FormC);
        var slug = new StringBuilder(normalized.Length);
        foreach (var rune in normalized.EnumerateRunes())
        {
            var value = rune.Value;
            var keep = value is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '.' or '_' or '-';
            slug.Append(keep ? (char)value : '_');
        }
        return slug.ToString();
    }

    /// Mesmo nome que o `cswap` 1.8.0 usa em `desktop/<nome>`.
    internal static string ProfileName(string email, string? organizationUuid)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{email}\n{organizationUuid ?? ""}"));
        var suffix = Convert.ToHexString(hash.AsSpan(0, 4)).ToLower(CultureInfo.InvariantCulture);
        return $"{SlugifyEmail(email)}-{suffix}";
    }

    internal static string FolderFor(string userProfile, string email, string? organizationUuid) =>
        Path.Combine(userProfile, BackupFolder, DesktopFolderName, ProfileName(email, organizationUuid));

    internal static string FolderFor(Account account) =>
        FolderFor(UserProfile, account.Email, account.OrganizationUuid);

    /// Só verifica se a pasta está vazia ou não existe; nunca lê nem grava os arquivos dela.
    internal static bool IsEmptyOrMissing(string folder)
    {
        if (!Directory.Exists(folder)) return true;
        try
        {
            using var entries = Directory.EnumerateFileSystemEntries(folder).GetEnumerator();
            return !entries.MoveNext();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    internal static bool IsFirstUse(Account account) => IsEmptyOrMissing(FolderFor(account));

    // Cria desktop e a pasta só se .claude-swap-backup existir.
    static string EnsureFolder(Account account)
    {
        var folder = FolderFor(account);
        if (Directory.Exists(Path.Combine(UserProfile, BackupFolder)))
            Directory.CreateDirectory(folder);
        return folder;
    }

    public static async Task OpenNormalAsync()
    {
        var launcher = Detect();
        if (launcher == DesktopLauncher.None) throw new CSwapException(MissingMessage);
        var executable = launcher == DesktopLauncher.PerUser ? PerUserLauncher(LocalAppData) : MsixLauncher(LocalAppData);
        await Task.Run(() => Launch(executable, []));
    }

    public static async Task<string?> OpenSeparateAsync(Account account)
    {
        var launcher = Detect();
        if (launcher == DesktopLauncher.PerUser) return await OpenWithCSwapAsync(account);
        if (launcher == DesktopLauncher.Msix)
        {
            var firstUse = IsFirstUse(account);
            var folder = EnsureFolder(account);
            var executable = MsixLauncher(LocalAppData);
            await Task.Run(() => Launch(executable, [$"--user-data-dir={folder}"]));
            return firstUse ? FirstUseText(account) : null;
        }
        throw new CSwapException(MissingMessage);
    }

    static async Task<string?> OpenWithCSwapAsync(Account account)
    {
        var (code, output, error) = await CSwap.RunAsync("desktop", account.Number.ToString());
        // Este comando não tem --json: os casos conhecidos são reconhecidos pelo texto.
        if (code != 0)
            throw new CSwapException(output.Contains("did not use the folder")
                ? "Esta versão do Claude Desktop não aceita janelas separadas por conta."
                : error.Contains("no launcher at")
                ? "Claude Desktop não encontrado em %LOCALAPPDATA%\\AnthropicClaude."
                : CSwap.ErrorText(output, error, code));
        if (output.Contains("Sign in there as")) return FirstUseText(account);
        if (output.Contains("Last signed in as"))
            return $"O último login nessa janela foi de outra conta, não de {account.Email}.";
        return null;
    }

    static void Launch(string executable, IReadOnlyList<string> args)
    {
        var info = new ProcessStartInfo(executable) { UseShellExecute = false };
        foreach (var arg in args) info.ArgumentList.Add(arg);
        CSwap.CleanEnvironment(info);
        StartProcess(info);
    }

    static void StartReal(ProcessStartInfo info)
    {
        using var process = Process.Start(info);
        if (process is null) throw new InvalidOperationException("Não foi possível iniciar o Claude Desktop.");
    }
}
