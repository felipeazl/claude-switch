using System.Collections;
using System.Globalization;
using System.Text.RegularExpressions;
using ClaudeSwitch;
using Microsoft.Win32;
using Xunit;
using Panel = ClaudeSwitch.Panel;

// Strings.Culture é global: um teste por vez.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

public class LanguageTests
{
    [Theory]
    // Sem escolha, vale o idioma do Windows; fora do português, inglês.
    [InlineData(null, "pt-BR", "pt")]
    [InlineData(null, "pt-PT", "pt")]
    [InlineData("auto", "pt-BR", "pt")]
    [InlineData("auto", "en-US", "en")]
    [InlineData(null, "es-ES", "en")]
    [InlineData(null, "de-DE", "en")]
    // A escolha salva vence o Windows.
    [InlineData("en", "pt-BR", "en")]
    [InlineData("pt", "en-US", "pt")]
    // Um valor desconhecido no registro conta como automático.
    [InlineData("xx", "pt-BR", "pt")]
    public void Resolve(string? choice, string windows, string expected) =>
        Assert.Equal(expected, Language.Resolve(choice, CultureInfo.GetCultureInfo(windows)));

    static Dictionary<string, string> Texts(CultureInfo culture) =>
        Strings.ResourceManager.GetResourceSet(culture, true, false)!.Cast<DictionaryEntry>()
            .ToDictionary(e => (string)e.Key, e => (string)e.Value!);

    static string[] Placeholders(string text) =>
        [.. Regex.Matches(text, @"\{\d+\}").Select(m => m.Value).Distinct().Order()];

    [Fact]
    public void BothLanguagesHaveTheSameTextsAndPlaceholders()
    {
        var english = Texts(CultureInfo.InvariantCulture);
        var portuguese = Texts(CultureInfo.GetCultureInfo("pt"));
        Assert.Equal(english.Keys.Order(), portuguese.Keys.Order());
        Assert.All(english, e => Assert.Equal(Placeholders(e.Value), Placeholders(portuguese[e.Key])));
        Assert.All(english.Values.Concat(portuguese.Values), t => Assert.False(string.IsNullOrWhiteSpace(t)));
    }

    [Theory]
    [InlineData("pt", "Usar esta conta", "US$ 1.250,04 de US$ 2.000,00", "Libera em 2h 11m")]
    [InlineData("en", "Use this account", "US$ 1,250.04 of US$ 2,000.00", "Resets in 2h 11m")]
    public void PanelTexts(string language, string action, string spend, string reset)
    {
        Language.Apply(language);
        Assert.Equal(action, Panel.ActionLabel(new Account(1, "a@example.com", false, "ok", null, null, null, null, null)));
        Assert.Equal(spend, Panel.SpendText(new Spend(1250.04, 2000, 60, "USD", null)));
        Assert.Equal(reset, Panel.RemainingText(DateTimeOffset.Now.AddHours(2).AddMinutes(11).AddSeconds(30)));
    }

    [Fact]
    public async Task ChoiceReachesOtherThreads()
    {
        Language.Apply("pt");
        Assert.Equal("Sair", await Task.Run(() => Strings.Quit, TestContext.Current.CancellationToken));
        Language.Apply("en");
        Assert.Equal("Quit", await Task.Run(() => Strings.Quit, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void ChoiceIsSavedNextToTheOtherOptions()
    {
        const string root = @"Software\ClaudeSwitchTests";
        Registry.CurrentUser.DeleteSubKeyTree(root, false);
        try
        {
            using (var key = Registry.CurrentUser.CreateSubKey(root)) key.SetValue("AutoSwitch", 1);
            using (var app = new TrayApp(root, trayVisible: false))
            {
                Assert.Equal(Language.Auto, app.LanguageChoice);
                app.LanguageChoice = Language.Portuguese;
                Assert.Equal("Sair", Strings.Quit);
                app.LanguageChoice = Language.English;
                Assert.Equal("Quit", Strings.Quit);
            }
            Language.Apply(Language.Portuguese);
            using (var reopened = new TrayApp(root, trayVisible: false))
            {
                Assert.Equal("Quit", Strings.Quit);
                Assert.True(reopened.AutoSwitch);
            }
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(root, false); }
    }
}
