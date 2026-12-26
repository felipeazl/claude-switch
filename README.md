# Troca Conta

App para a bandeja do Windows que mostra quanto você já usou de cada conta do
Claude Code e troca de conta com um clique.

| Tema claro | Tema escuro |
|:---:|:---:|
| <img src="docs/painel-claro.png" width="340" alt="Painel no tema claro com duas contas, barras de uso e botões"> | <img src="docs/painel-escuro.png" width="340" alt="O mesmo painel no tema escuro"> |

<sub>Dados de exemplo. Imagens capturadas no Wine; no Windows, a fonte e os detalhes podem variar.</sub>

- Uso da sessão (5 h) e da semana de cada conta, com o tempo até liberar.
- Cadastro das contas pelo próprio app, sem terminal.
- Troca manual com um clique, ou automática perto do limite.
- Abre uma janela do Claude Desktop separada para cada conta (experimental).

> **Versão inicial.** Testada no Wine com um `cswap` simulado, ainda não em um
> Windows real. Se algo falhar, abra uma [issue](https://github.com/felipeazl/claude-switch/issues).

## Instalação

**Antes de começar:** você precisa do Windows 10 ou 11 e do
[Claude Code](https://code.claude.com) instalado e logado em uma das contas.

### 1. Rode o instalador

Abra o **PowerShell** (não precisa ser como administrador) e cole:

```powershell
irm https://raw.githubusercontent.com/felipeazl/claude-switch/main/instalar.ps1 | iex
```

O [script](instalar.ps1) instala só o que faltar:

| O quê | Para quê |
|---|---|
| [uv](https://docs.astral.sh/uv/) | Instalar o `cswap`, com o Python que ele usa |
| [claude-swap](https://github.com/realiti4/claude-swap) (`cswap`) | Guardar as contas, trocar o login e ler o uso |
| SDK do .NET 10 | Compilar o app no seu computador |
| Troca Conta | Em `%LOCALAPPDATA%\Programs\TrocaConta`, com atalho no menu Iniciar |

O Windows pode pedir sua confirmação para instalar o SDK do .NET.

No fim, o painel do app abre sozinho. O terminal não é mais necessário.

### 2. Salve a primeira conta

Clique em **Salvar a conta em uso no Claude Code**.

<img src="docs/primeira-vez.png" width="340" alt="Painel sem contas, com as opções de salvar a conta em uso e adicionar outra">

### 3. Adicione a outra conta

Clique em **Adicionar outra conta…** e siga a janela:

1. Clique em **Abrir em janela anônima** e entre na outra conta.
2. Copie o código que a página mostrar, cole no campo e clique em **Entrar**.

<img src="docs/adicionar-conta.png" width="400" alt="Janela com os botões para abrir ou copiar o link e o campo para colar o código">

> Não use `/logout` no Claude Code para trocar de conta: isso pode invalidar o
> login salvo.

### Onde fica o app

Clique no ícone <img src="docs/icone.png" width="17" alt="com o número do uso"> perto do relógio para abrir o painel. Se ele não
aparecer, procure na setinha **^** e arraste-o para a barra.

## Como usar

| Para | Faça |
|---|---|
| Trocar de conta | Clique no botão de seleção ou no cartão da conta |
| Ver o uso sem abrir o painel | Olhe o ícone: ele mostra o maior uso da conta ativa, entre sessão e semana |
| Trocar sozinho | Ligue **Trocar ao chegar no limite** (90%, regra do `cswap`) |
| Abrir junto com o Windows | Ligue **Iniciar com o Windows** |
| Dar um nome a uma conta | Clique em **Renomear** |
| Tirar uma conta do app | Clique em **Remover** |
| Usar uma conta no Claude Desktop | Clique em **Abrir no Desktop** |

As cores indicam o uso: azul até 75%, laranja de 75% a 90% e vermelho a partir de 90%.

### Onde a troca vale

- **Terminal e extensão do VS Code:** sim, normalmente já na próxima mensagem.
- **Claude Desktop:** não, porque ele tem um login próprio. O **Abrir no Desktop**
  abre uma janela separada para a conta. Entre nela uma vez, de preferência por
  e-mail, com a opção **Log in with code**.

## Problemas comuns

**Aparece "Entrar" no lugar do botão de seleção.** O login da conta expirou. Clique no
cartão para entrar de novo.

<img src="docs/login-expirado.png" width="340" alt="Painel com uma conta cujo login expirou">

**"cswap não encontrado".** Rode o instalador de novo. Se continuar, feche o app em
**Sair** e abra-o outra vez.

**"Claude Desktop não encontrado".** O recurso só funciona com o Claude Desktop
instalado por usuário, em `%LOCALAPPDATA%\AnthropicClaude\claude.exe`. A versão MSIX
não é compatível.

**Troquei de conta e o app voltou para a anterior.** Com a troca automática ligada, ele
sai de uma conta que já passou do limite. Desligue a opção para escolher à mão.

## Atualizar

Rode o comando de instalação de novo. Suas contas são mantidas.

## Desinstalar

Feche o app em **Sair** e rode:

```powershell
Remove-Item -Recurse "$env:LOCALAPPDATA\Programs\TrocaConta"
Remove-Item "$([Environment]::GetFolderPath('Programs'))\Troca Conta.lnk"
Remove-ItemProperty HKCU:\Software\Microsoft\Windows\CurrentVersion\Run TrocaConta -ErrorAction SilentlyContinue
Remove-Item -Recurse HKCU:\Software\TrocaConta -ErrorAction SilentlyContinue
```

Para apagar também as contas salvas e o `cswap`:

```powershell
cswap purge
uv tool uninstall claude-swap
```

## Segurança

O app não lê nem grava seus tokens. Ao adicionar uma conta, ele só repassa ao `cswap` o
código que você cola. O `cswap` guarda os logins em `%USERPROFILE%\.claude-swap-backup`.
Não compartilhe essa pasta.

## Desenvolvimento

Com o SDK do .NET 10 e o `cswap` instalados:

```powershell
git clone https://github.com/felipeazl/claude-switch
cd claude-switch
dotnet run
```

Para instalar a partir da sua cópia:
`powershell -ExecutionPolicy Bypass -File .\instalar.ps1`

| Arquivo | O que faz |
|---|---|
| `CSwap.cs` | Executa o `cswap` e lê as respostas |
| `Program.cs` | Ícone da bandeja, atualização a cada 60 s, troca e opções |
| `Panel.cs` | O painel |
| `Dialogs.cs` | As janelas de adicionar e renomear conta |
| `instalar.ps1` | O instalador |

## Créditos

A gestão das contas é do [claude-swap](https://github.com/realiti4/claude-swap), de
Onur Cetinkol. A ideia veio do
[Switcher for Claude](https://github.com/LuisFilipe404/switcher-for-claude), para macOS.

Projeto independente, não afiliado à Anthropic.

## Licença

[MIT](LICENSE)
