# Claude Switch

**English** · [Português](README.pt-BR.md)

Windows tray app that shows how much of each Claude Code account you have used and
switches accounts in one click.

| Light theme | Dark theme |
|:---:|:---:|
| <img src="docs/en/panel-light.png" width="340" alt="Panel in the light theme with two accounts, session and week bars, Use this account and Open in Desktop buttons, and a ⋯ menu"> | <img src="docs/en/panel-dark.png" width="340" alt="The same panel in the dark theme"> |

<sub>Sample data with fictional accounts.</sub>

- Usage for the session (5h), the week, each model (e.g. **Week · Fable**) and extra usage of each account, with the time until it resets.
- Add accounts in the panel itself, with no terminal and no extra windows.
- Switch by hand with **Use this account**, or automatically near the limit.
- Open Claude Desktop for each account: the account you already use in the regular Desktop, or a separate window with its own login and conversation list.
- In English or Portuguese, following Windows or your own choice.

> **Early version.** Tested on Windows 11 with Pro and Team accounts. If something fails, open an [issue](https://github.com/felipeazl/claude-switch/issues).

## Install

**Before you start:** you need Windows 10 or 11 and
[Claude Code](https://code.claude.com), installed and signed in to one of your accounts.

### 1. Run the installer

Open **PowerShell** from the Start menu, paste the command and press **Enter**. You don't need to be an administrator.

```powershell
irm https://raw.githubusercontent.com/felipeazl/claude-switch/main/instalar.ps1 | iex
```

A window opens:

<img src="docs/en/install.png" width="432" alt="Installation window, with the language choice, the Start with Windows option and the Install button">

1. Choose the language: English or Portuguese. The Windows language comes selected, or English if Windows uses another one.
2. Choose whether the app starts with Windows and click **Install**.
3. At the end, click **Open Claude Switch**.

You can [change the language later](#how-to-use) in the icon's menu. What gets installed:

| What | Why |
|---|---|
| Claude Switch | In `%LOCALAPPDATA%\Programs\ClaudeSwitch`, with a Start menu shortcut |
| [uv](https://docs.astral.sh/uv/), if missing | Installs `cswap`, with the Python it uses |
| [claude-swap](https://github.com/realiti4/claude-swap) (`cswap`) | Stores the accounts, switches the login and reads the usage |

Everything is downloaded during the installation, so you need an internet connection.

> The app is not digitally signed yet. If **Smart App Control** is on in Windows 11, it may stop
> the app from opening.

### 2. Save the first account

The first time, the panel shows **Save the account in use** (the one already signed in to Claude Code) and **Add account**. Click **Save the account in use**.

<img src="docs/en/first-run.png" width="340" alt="Panel with no accounts, showing Save the account in use and Add account">

### 3. Add the other account

Click **Add account** in the panel. The sign-in opens inside it:

1. Click **Open private window** and sign in to the other account, or click **Copy link** and open the link yourself.
2. Copy the code shown on the page, paste it under **Paste the code** and click **Sign in**.

The panel stays open while you use the browser; the back arrow or **Esc** cancels the sign-in. If the code is incomplete, a message asks you to copy all of it again; after an error, **Try again** starts over. For an account whose login has expired, use **Sign in again** on its card: the same screen opens, with the right email.

<img src="docs/en/add-account.png" width="340" alt="Add account screen in the panel, with the Open private window and Copy link buttons and the field to paste the code">

> Don't use `/logout` in Claude Code to switch accounts: it may invalidate the
> saved login.

### Where to find the app

Click the <img src="docs/icone.png" width="17" alt="Claude Switch icon with the usage bar"> icon near the clock to open the panel. If you
don't see it, look under the **^** arrow and drag it to the taskbar.

## How to use

| To | Do this |
|---|---|
| Switch accounts | Click **Use this account** on the card (the card in use doesn't switch) |
| Switch without opening the panel | Right-click the icon and pick the account |
| See the usage without opening the panel | Look at the icon: its bar shows the highest percentage of the active account, between session and week |
| See more accounts | Scroll the account list with the mouse wheel; the options stay fixed at the bottom |
| Switch automatically | Turn on **Switch near the limit** (90%, a `cswap` rule) |
| Open with Windows | Turn on **Start with Windows** |
| Refresh now | Click the refresh icon in the header |
| Add another account | Click **Add account** in the panel (or **Add another account…** in the icon's menu) and sign in on the same screen |
| Sign in to an account again | Click **Sign in again** on its card; the sign-in screen opens in the panel |
| Name an account | Click **⋯** on the card, choose **Rename**, type the name (up to 40 characters; leave it blank to use the email) and click **Save** |
| Remove an account from the app | Click **⋯** on the card, choose **Remove** and confirm with **Remove account** in the panel; **Cancel** has the initial focus |
| Open an account's Claude Desktop | Click **Open in Desktop** on the card. The first time, the app asks whether the account is already in your Claude Desktop: **Yes, open regular** opens the regular Desktop; **No, separate window** opens a separate one |
| Change the regular Desktop account | Click **⋯** on the card and choose **Use the regular Desktop**; to send the account back to a separate window, choose **Use a separate window** |
| Use the panel without a mouse | **Tab** and **Shift+Tab** move through fields and buttons; **Enter** or **Space** activates them; **Esc** goes back or closes the panel |
| Change the language | Right-click the icon, open **Idioma / Language** and choose **Automatic**, **Português** or **English**. It changes right away |
| Quit the app | Right-click the icon near the clock and choose **Quit** |

**Use this account** switches Claude Code in the terminal and in VS Code, and doesn't change the Desktop. **Open in Desktop** opens each account's Claude Desktop, with its own conversation list. The first time in a separate window, sign in with the account's email and prefer **Log in with code**: the email link may open your regular Desktop.

The colors show the usage: terracotta up to 75%, yellow from 75% to 90% and red from 90%, on
the bar and, from 75%, on the number. The account in use has a terracotta border, and its
second line starts with a highlighted **In use**, followed by the plan, "old reading", the
organization (when the email is repeated and you chose a name) and the email (only when you chose
a name). Long lines are cut at the end with an ellipsis. With no details, an account that is not
in use shows **Account N**. Errors and actions such as **Sign in again** and **Restore login**
are highlighted.

Each card shows only the limits that `cswap` reports: session, week, each model
(**Week · Fable**), **Extra usage** (e.g. "US$ 50.04 of US$ 50.00", with the time until it resets,
if any) and, if a request was refused because of a limit, a **Limit reached** line with the time until it
resets. Times never show seconds: under 1 minute you see "Resets in less than 1 min". The tray icon
uses only the session and the week.

### Where the switch applies

- **Terminal and VS Code extension:** **Use this account** switches Claude Code in both, usually from the next message on. It doesn't change the Desktop.
- **Claude Desktop:** each account has its own, with an independent login and conversation list. **Open in Desktop** opens the regular Desktop for the account you already use there and a separate window for the others.

The **Open in Desktop** button appears when Claude Desktop is installed per user (`%LOCALAPPDATA%\AnthropicClaude\claude.exe`) or as MSIX (`%LOCALAPPDATA%\Microsoft\WindowsApps\claude-desktop.exe`). With MSIX, the app uses the `--user-data-dir` argument, which Anthropic doesn't document and may change in future versions. Accounts that use an API key don't have the button.

## Troubleshooting

**The card shows "Sign in again".** The account's login has expired. Click
**Sign in again** to open the sign-in screen in the panel.

<img src="docs/en/login-expired.png" width="340" alt="Panel with an account whose login has expired and the Sign in again and Open in Desktop buttons">

**The code was refused as incomplete.** Copy the whole code shown on the page, including the `#` in the middle, and click **Sign in** again. If the sign-in ends in an error, use **Try again**.

**"An earlier sign-in is stuck in the background."** An old sign-in didn't finish and still holds the `cswap` folder. Restart the computer and try again.

**"The login in use belongs to another account."** Claude Code is using another account's login.
Click **Restore login** to try again.

**"Auto switch: …".** Automatic switching ran into an error; the panel shows the `cswap`
message at the top. Click the refresh icon to try again.

**"cswap not found".** Run the installer again. If it continues, close the app with
**Quit** (right-click menu on the icon) and open it again.

**"Open in Desktop" doesn't appear.** The button needs Claude Desktop installed in one of the two
locations listed in [Where the switch applies](#where-the-switch-applies), and accounts
that use an API key don't have it.

**Signing in to the separate window goes back to the regular Desktop.** This happens with the Google
button and with the email link, because Windows hands the browser's reply to the regular Desktop. In the
separate window, type the account's email (the same one used with Google), open the link you receive in the browser, decline
to open the app, choose **Log in with code** and paste the code in the separate window.

**The app asked whether the account is already in your Claude Desktop.** Choose **Yes, open regular**
only for the account you already use in the regular Desktop; the others open in a separate window
with their own login and conversation list. You can change this in the card's **⋯** menu.

**"Close this account's Claude Desktop window (File > Exit) and try again."** To remove an
account, its Desktop window must be closed. Closing only the window doesn't quit the
app: use **File > Exit** in the window's menu.

**I switched accounts and the app went back to the previous one.** With automatic switching on, it
leaves an account that is already past the limit. Turn the option off to choose by hand.

**An error message is in English while the app is in Portuguese.** Errors the app doesn't recognize are
shown exactly as `cswap` wrote them.

## Update

Run the install command again. Your accounts, options and language are kept.

If you used Troca Conta, the app's old name, just run the installer too: your account names and options are kept.

## Uninstall

Run this command in **PowerShell**:

```powershell
irm https://raw.githubusercontent.com/felipeazl/claude-switch/main/desinstalar.ps1 | iex
```

Or open **Settings > Apps** in Windows, find **Claude Switch** and click **Uninstall**.
Both open the same window:

<img src="docs/en/uninstall.png" width="432" alt="Uninstall window, with the option to also delete the saved accounts and the Cancel and Uninstall buttons">

The saved accounts and `cswap` stay on the computer for the next installation, unless you turn on
**Also delete the saved accounts and cswap**. The account names and options are always removed.

> That option also deletes the separate Claude Desktop windows, with the login and conversation list of each one,
> and any conversation transcripts that only `cswap` has kept. This cannot be undone.

`uv` is not removed, because other programs may use it.

## Security

The app doesn't read or write your tokens. When you add an account, it only passes the code you
paste to `cswap`; the code is not saved or logged. For Claude Desktop, the app only checks whether
the separate window's folder is empty, to know if it is the first use; it doesn't read or
write files inside it. `cswap` keeps the logins in `%USERPROFILE%\.claude-swap-backup`.
Don't share that folder.

## Development

With the .NET 10 SDK and `cswap` installed:

```powershell
git clone https://github.com/felipeazl/claude-switch
cd claude-switch
dotnet run
```

To open the panel with fictional accounts, without `cswap`: `dotnet run -- --demo`.
To redo the images in this README in both languages: `dotnet run -- --demo docs`.
To run the tests: `dotnet test tests`.

To test the installation with your copy, build the package and run the installer, which then uses that package:

```powershell
dotnet publish ClaudeSwitch.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:DebugType=none -o publicado
Compress-Archive publicado\ClaudeSwitch.exe, desinstalar.ps1 publicado\ClaudeSwitch.zip -Force
powershell -ExecutionPolicy Bypass -File instalar.ps1
```

To release a version, raise `<Version>` in `ClaudeSwitch.csproj` and bring the change to `main`:
GitHub Actions tests and publishes `ClaudeSwitch.zip`, which the installer downloads.

| File | What it does |
|---|---|
| `ClaudeSwitch.csproj` | The app project (builds `ClaudeSwitch.exe`) |
| `CSwap.cs` | Runs `cswap` and reads its answers |
| `Program.cs` | Tray icon, refresh every 60 s, switching and options |
| `Desktop.cs` | Finds Claude Desktop, works out each account's folder and opens the regular Desktop or the separate window |
| `Panel.cs` | The panel and the drawing of the cards |
| `Screens.cs` | Inner screens: sign-in, rename, remove and the Desktop question |
| `Dialogs.cs` | Opens the link in a private browser window |
| `Language.cs` | Picks the language: the saved choice, the Windows one or English |
| `Strings.resx` and `Strings.pt.resx` | The app's texts in English and Portuguese |
| `Demo.cs` | The demo panel and the README images |
| `instalar.ps1` | The install and update window |
| `desinstalar.ps1` | The uninstall window |
| `tests/` | Language and installer tests, run on Windows by GitHub Actions |

To add another language, create `Strings.<language>.resx` and add it to `Language.cs`, the menu
(`Program.cs`), the scripts `instalar.ps1` and `desinstalar.ps1` and `SatelliteResourceLanguages` in the `.csproj`.

## Credits

Account management is by [claude-swap](https://github.com/realiti4/claude-swap), by
Onur Cetinkol. The idea came from
[Switcher for Claude](https://github.com/LuisFilipe404/switcher-for-claude), for macOS.

Independent project, not affiliated with Anthropic.

## License

[MIT](LICENSE)
