# Claude Switch

[English](README.md) · **Português**

App para a bandeja do Windows que mostra quanto você já usou de cada conta do
Claude Code e troca de conta com um clique.

| Tema claro | Tema escuro |
|:---:|:---:|
| <img src="docs/pt/panel-light.png" width="340" alt="Painel no tema claro com duas contas, barras de sessão e semana, botões Usar esta conta e Abrir no Desktop, e menu ⋯"> | <img src="docs/pt/panel-dark.png" width="340" alt="O mesmo painel no tema escuro"> |

<sub>Dados de exemplo, com contas fictícias.</sub>

- Uso da sessão (5 h), da semana, de cada modelo (ex.: **Semana · Fable**) e dos créditos extras de cada conta, com o tempo até liberar.
- Cadastro das contas pelo próprio painel, sem terminal e sem janelas separadas.
- Troca manual pelo botão **Usar esta conta**, ou automática perto do limite.
- Abre o Claude Desktop de cada conta: a conta que você já usa no Desktop normal ou uma janela separada, com login e lista de conversas próprios.
- Em português ou inglês, conforme o Windows ou a sua escolha.

> **Versão inicial.** Testada no Windows 11 com contas Pro e Team. Se algo falhar, abra uma [issue](https://github.com/felipeazl/claude-switch/issues).

## Instalação

**Antes de começar:** você precisa do Windows 10 ou 11 e do
[Claude Code](https://code.claude.com) instalado e logado em uma das contas.

### 1. Rode o instalador

Abra o **PowerShell** pelo menu Iniciar, cole o comando e tecle **Enter**. Não precisa ser administrador.

```powershell
irm https://raw.githubusercontent.com/felipeazl/claude-switch/main/instalar.ps1 | iex
```

Uma janela abre:

<img src="docs/pt/install.png" width="432" alt="Janela de instalação, com a escolha do idioma, a opção Iniciar com o Windows e o botão Instalar">

1. Escolha o idioma: português ou inglês. A tela já vem com o do Windows, ou com inglês se ele estiver em outro idioma.
2. Escolha se o app deve iniciar com o Windows e clique em **Instalar**.
3. No fim, clique em **Abrir o Claude Switch**.

Dá para [mudar o idioma depois](#como-usar) pelo menu do ícone. O que é instalado:

| O quê | Para quê |
|---|---|
| Claude Switch | Em `%LOCALAPPDATA%\Programs\ClaudeSwitch`, com atalho no menu Iniciar |
| [uv](https://docs.astral.sh/uv/), se faltar | Instalar o `cswap`, com o Python que ele usa |
| [claude-swap](https://github.com/realiti4/claude-swap) (`cswap`) | Guardar as contas, trocar o login e ler o uso |

Tudo é baixado durante a instalação, então é preciso estar conectado à internet.

> O app ainda não tem assinatura digital. Se o **Controle Inteligente de Aplicativos** do Windows 11 estiver
> ligado, ele pode impedir o app de abrir.

### 2. Salve a primeira conta

Na primeira vez, o painel mostra **Salvar a conta em uso** (a conta já logada no Claude Code) e **Adicionar conta**. Clique em **Salvar a conta em uso**.

<img src="docs/pt/first-run.png" width="340" alt="Painel sem contas, com as opções Salvar a conta em uso e Adicionar conta">

### 3. Adicione a outra conta

Clique em **Adicionar conta** no painel. O login abre dentro dele:

1. Clique em **Abrir janela anônima** e entre na outra conta — ou em **Copiar link** e abra o link você mesmo.
2. Copie o código que a página mostrar, cole no campo **Cole o código** e clique em **Entrar**.

O painel continua aberto enquanto você usa o navegador; **Voltar** ou **Esc** cancela o login. Se o código vier incompleto, a mensagem pede para copiar tudo de novo; em erro, **Tentar de novo** recomeça. Para uma conta que expirou, use **Entrar de novo** no cartão dela: a mesma tela abre, já com o e-mail certo.

<img src="docs/pt/add-account.png" width="340" alt="Tela de adicionar conta no painel, com os botões Abrir janela anônima e Copiar link, e o campo para colar o código">

> Não use `/logout` no Claude Code para trocar de conta: isso pode invalidar o
> login salvo.

### Onde fica o app

Clique no ícone <img src="docs/icone.png" width="17" alt="Ícone do Claude Switch com a barra de uso"> perto do relógio para abrir o painel. Se ele não
aparecer, procure na setinha **^** e arraste-o para a barra.

## Como usar

| Para | Faça |
|---|---|
| Trocar de conta | Clique no botão **Usar esta conta** do cartão (o cartão em uso não troca) |
| Ver o uso sem abrir o painel | Olhe o ícone: ele mostra a barra e a maior porcentagem da conta ativa, entre sessão e semana |
| Ver mais contas | Role a lista de contas com a roda do mouse; as opções ficam fixas embaixo |
| Trocar sozinho | Ligue **Trocar ao chegar no limite** (90%, regra do `cswap`) |
| Abrir junto com o Windows | Ligue **Iniciar com o Windows** |
| Atualizar agora | Clique no ícone de atualizar no cabeçalho |
| Adicionar outra conta | Clique em **Adicionar conta** no painel (ou **Adicionar outra conta…** no menu do ícone) e faça o login na mesma tela |
| Entrar de novo numa conta | Clique em **Entrar de novo** no cartão dela; a tela de login abre no painel |
| Dar um nome a uma conta | Clique em **⋯** no cartão, escolha **Renomear**, digite o nome (até 40 caracteres; em branco usa o e-mail) e clique em **Salvar** |
| Tirar uma conta do app | Clique em **⋯** no cartão, escolha **Remover** e confirme em **Remover conta** no painel; **Cancelar** é o foco inicial |
| Abrir o Claude Desktop de uma conta | Clique em **Abrir no Desktop** no cartão. Na primeira vez o app pergunta se a conta já está no seu Claude Desktop: **Sim, abrir o normal** abre o Desktop normal; **Não, janela separada** abre uma janela à parte |
| Trocar a conta do Desktop normal | Clique em **⋯** no cartão e escolha **Usar o Desktop normal**; para a conta voltar à janela separada, escolha **Usar janela separada** |
| Andar pelo painel sem o mouse | **Tab** e **Shift+Tab** percorrem os campos e botões; **Enter** ou **Espaço** acionam; **Esc** volta da tela interna ou fecha o painel |
| Trocar de conta sem abrir o painel | Clique com o botão direito no ícone e escolha a conta |
| Mudar o idioma | Clique com o botão direito no ícone, abra **Idioma / Language** e escolha **Automático**, **Português** ou **English**. A mudança vale na hora |
| Sair do app | Clique com o botão direito no ícone ao lado do relógio e escolha **Sair** |

**Usar esta conta** troca o Claude Code do terminal e do VS Code e não muda o Desktop. **Abrir no Desktop** abre o Claude Desktop de cada conta; a lista de conversas é própria de cada conta. Na primeira vez em uma janela separada, entre nela com o e-mail da conta e prefira **Log in with code**: o link do e-mail pode abrir o seu Desktop normal.

As cores indicam o uso: terracota até 75%, amarelo de 75% a 90% e vermelho a partir de
90%, na barra e, a partir de 75%, no número. A conta em uso tem borda terracota e a segunda
linha começa com **Em uso** em destaque; nela vêm, nesta ordem, o plano, "leitura antiga", a
organização (quando o e-mail se repete e há nome escolhido) e o e-mail (só com nome escolhido).
O corte com reticências atinge o fim, sem cortar **Em uso** nem o plano; sem detalhes, a conta
em uso mostra só **Em uso** e a fora de uso mostra **Conta N**. Erros e ações como
**Entrar de novo** e **Restaurar login** aparecem em destaque.

Cada cartão mostra só os limites que o `cswap` informar: sessão, semana, cada modelo
(**Semana · Fable**), **Créditos extras** (ex.: "US$ 50,04 de US$ 50,00", com o tempo até liberar
quando houver) e, se houver um pedido recusado por limite, a linha **Limite atingido** com o
tempo até liberar. O tempo nunca mostra segundos: abaixo de 1 minuto aparece "Libera em menos
de 1 min". O ícone da bandeja continua usando só sessão e semana.

### Onde a troca vale

- **Terminal e extensão do VS Code:** o **Usar esta conta** troca o Claude Code do terminal e do VS Code, normalmente já na próxima mensagem. Não muda o Desktop.
- **Claude Desktop:** cada conta tem o seu próprio Claude Desktop, com login e lista de conversas independentes. O **Abrir no Desktop** abre o Desktop normal para a conta que você já usa nele e uma janela separada para as outras. Na primeira vez em uma janela separada, entre com o e-mail da conta e prefira **Log in with code**.

O botão **Abrir no Desktop** aparece com o Claude Desktop instalado por usuário (`%LOCALAPPDATA%\AnthropicClaude\claude.exe`) ou com a versão MSIX (`%LOCALAPPDATA%\Microsoft\WindowsApps\claude-desktop.exe`). Na MSIX, o app usa o argumento `--user-data-dir`, um recurso não documentado pela Anthropic que pode mudar em versões futuras. Contas que usam chave de API não têm o botão.

## Problemas comuns

**O cartão mostra "Entrar de novo".** O login da conta expirou. Clique no botão
**Entrar de novo** para abrir a tela de login no painel.

<img src="docs/pt/login-expired.png" width="340" alt="Painel com uma conta cujo login expirou e os botões Entrar de novo e Abrir no Desktop">

**O código foi recusado como incompleto.** Copie o código inteiro que a página mostra, inclusive o `#` do meio, e clique em **Entrar** de novo. Se o login terminar em erro, use **Tentar de novo**.

**"Um login anterior ficou preso em segundo plano."** Um login antigo não terminou e ainda segura a pasta do `cswap`. Reinicie o computador e tente de novo.

**"O login em uso é de outra conta."** O Claude Code está com o login de outra conta.
Clique em **Restaurar login** para tentar de novo.

**"Troca automática: …".** A troca automática encontrou um erro; o painel mostra a
mensagem do `cswap` no topo. Clique no ícone de atualizar para tentar de novo.

**"cswap não encontrado".** Rode o instalador de novo. Se continuar, feche o app em
**Sair** (menu do botão direito no ícone) e abra-o outra vez.

**Não aparece "Abrir no Desktop".** O botão fica no cartão e só aparece com o Claude
Desktop instalado por usuário, em `%LOCALAPPDATA%\AnthropicClaude\claude.exe`, ou com a
versão MSIX, em `%LOCALAPPDATA%\Microsoft\WindowsApps\claude-desktop.exe`.
Contas que usam chave de API não têm o botão.

**O login na janela separada volta para o Desktop normal.** Acontece com o botão do Google e com
o link do e-mail, porque o Windows entrega o retorno do navegador ao Desktop normal. Na janela
separada, digite o e-mail da conta (o mesmo do Google), abra o link recebido no navegador, recuse
abrir o aplicativo, escolha **Log in with code** e cole o código na janela separada.

**O app perguntou se a conta já está no seu Claude Desktop.** Escolha **Sim, abrir o normal**
apenas para a conta que você já usa no Desktop normal; as outras abrem em uma janela separada,
com login e lista de conversas próprios. A escolha pode ser trocada no menu **⋯** do cartão.

**"Feche a janela do Claude Desktop desta conta (File > Exit) e tente de novo."** Ao remover
uma conta, a janela do Desktop dela precisa estar fechada. Fechar só a janela não encerra o
aplicativo: use **File > Exit** no menu da janela.

**Troquei de conta e o app voltou para a anterior.** Com a troca automática ligada, ele
sai de uma conta que já passou do limite. Desligue a opção para escolher à mão.

**Uma mensagem de erro aparece em inglês com o app em português.** Os erros que o app não
reconhece são mostrados como o `cswap` os escreveu.

## Atualizar

Rode o comando de instalação de novo. Suas contas, opções e o idioma são mantidos.

Quem usava o Troca Conta também só precisa rodar o instalador: os apelidos e as opções são mantidos.

## Desinstalar

Rode este comando no **PowerShell**:

```powershell
irm https://raw.githubusercontent.com/felipeazl/claude-switch/main/desinstalar.ps1 | iex
```

Ou abra **Configurações > Aplicativos** no Windows, procure **Claude Switch** e clique em **Desinstalar**.
Os dois abrem a mesma janela:

<img src="docs/pt/uninstall.png" width="432" alt="Janela de desinstalação, com a opção de apagar também as contas salvas e os botões Cancelar e Desinstalar">

As contas salvas e o `cswap` continuam no computador para uma próxima instalação, a não ser que você
ligue **Apagar também as contas salvas e o cswap**. Os apelidos e as opções são sempre removidos.

> Essa opção também apaga as janelas separadas do Claude Desktop, com o login e a lista de conversas de cada uma,
> e as transcrições de conversas que só o `cswap` guardou. Não dá para desfazer.

O `uv` não é removido, porque outros programas podem usá-lo.

## Segurança

O app não lê nem grava seus tokens. Ao adicionar uma conta, ele só repassa ao `cswap` o
código que você cola; o código não é gravado nem registrado. Para o Claude Desktop, o app
só verifica se a pasta da janela separada está vazia, para saber se é o primeiro uso; ele
não lê nem grava arquivos dentro dela. O `cswap` guarda os logins em
`%USERPROFILE%\.claude-swap-backup`. Não compartilhe essa pasta.

## Desenvolvimento

Com o SDK do .NET 10 e o `cswap` instalados:

```powershell
git clone https://github.com/felipeazl/claude-switch
cd claude-switch
dotnet run
```

Para abrir o painel com contas fictícias, sem o `cswap`: `dotnet run -- --demo`.
Para refazer as imagens deste README nos dois idiomas: `dotnet run -- --demo docs`.
Para rodar os testes: `dotnet test tests`.

Para testar a instalação com a sua cópia, monte o pacote e rode o instalador, que passa a usar esse pacote:

```powershell
dotnet publish ClaudeSwitch.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:DebugType=none -o publicado
Compress-Archive publicado\ClaudeSwitch.exe, desinstalar.ps1 publicado\ClaudeSwitch.zip -Force
powershell -ExecutionPolicy Bypass -File instalar.ps1
```

Para lançar uma versão, aumente a `<Version>` no `ClaudeSwitch.csproj` e leve a mudança para a `main`:
o GitHub Actions testa e publica o `ClaudeSwitch.zip`, que o instalador baixa.

| Arquivo | O que faz |
|---|---|
| `ClaudeSwitch.csproj` | O projeto do app (gera o `ClaudeSwitch.exe`) |
| `CSwap.cs` | Executa o `cswap` e lê as respostas |
| `Program.cs` | Ícone da bandeja, atualização a cada 60 s, troca e opções |
| `Desktop.cs` | Encontra o Claude Desktop, calcula a pasta de cada conta e abre o Desktop normal ou a janela separada |
| `Panel.cs` | O painel e o desenho dos cartões |
| `Screens.cs` | Telas internas de login, renomear, remover e a pergunta do Desktop |
| `Dialogs.cs` | Abre o link numa janela anônima do navegador |
| `Language.cs` | Escolhe o idioma: a escolha salva, o do Windows ou inglês |
| `Strings.resx` e `Strings.pt.resx` | Os textos do app em inglês e em português |
| `Demo.cs` | O painel de demonstração e as imagens do README |
| `instalar.ps1` | A janela de instalação e atualização |
| `desinstalar.ps1` | A janela de desinstalação |
| `tests/` | Testes do idioma e do instalador, que rodam no Windows pelo GitHub Actions |

Para incluir outro idioma, crie o `Strings.<idioma>.resx` e acrescente-o em `Language.cs`, no menu
(`Program.cs`), nos scripts `instalar.ps1` e `desinstalar.ps1` e em `SatelliteResourceLanguages`, no `.csproj`.

## Créditos

A gestão das contas é do [claude-swap](https://github.com/realiti4/claude-swap), de
Onur Cetinkol. A ideia veio do
[Switcher for Claude](https://github.com/LuisFilipe404/switcher-for-claude), para macOS.

Projeto independente, não afiliado à Anthropic.

## Licença

[MIT](LICENSE)
