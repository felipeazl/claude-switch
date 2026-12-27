using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Win32;

namespace ClaudeSwitch;

/// Abre um endereço na janela anônima do navegador padrão, ou na do Edge se não souber como.
static class PrivateBrowser
{
    /// O programa de teste substitui para não abrir um navegador de verdade.
    internal static Func<string, bool> OpenAction { get; set; } = OpenReal;

    public static bool Open(string url) => OpenAction(url);

    static bool OpenReal(string url)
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
        return TryStart(browser, option, url) || TryStart("msedge.exe", "--inprivate", url);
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
