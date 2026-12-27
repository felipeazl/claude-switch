using System.Globalization;

namespace ClaudeSwitch;

/// Idioma do app: a escolha salva, depois o idioma do Windows, depois inglês.
/// Os textos ficam em Strings.resx (inglês) e Strings.pt.resx (português).
static class Language
{
    public const string ValueName = "Language";
    public const string Auto = "auto", Portuguese = "pt", English = "en";

    /// `CurrentUICulture` é o idioma da tela; `CurrentCulture` seria só o formato regional.
    public static string Resolve(string? choice, CultureInfo windows) =>
        choice is Portuguese or English ? choice
        : windows.TwoLetterISOLanguageName == Portuguese ? Portuguese : English;

    /// Vale para todas as threads, porque fica na classe dos textos e não na thread.
    public static void Apply(string? choice) =>
        Strings.Culture = CultureInfo.GetCultureInfo(Resolve(choice, CultureInfo.CurrentUICulture));

    /// Valores em dinheiro seguem o idioma do app: 50,04 em português e 50.04 em inglês.
    public static CultureInfo NumberCulture =>
        CultureInfo.GetCultureInfo(Strings.Culture?.Name == Portuguese ? "pt-BR" : "en-US");
}
