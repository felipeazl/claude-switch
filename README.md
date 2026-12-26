# Troca Conta

Ícone na bandeja do Windows para ver o uso de cada conta do Claude Code e trocar
entre elas. É só a interface: contas, tokens e trocas ficam com o
[claude-swap](https://github.com/realiti4/claude-swap) (`cswap`). Projeto pessoal,
não afiliado à Anthropic. Inspirado no
[Switcher for Claude](https://github.com/LuisFilipe404/switcher-for-claude) (macOS).

![Painel com o uso de duas contas de exemplo](painel.png)

## Requisito

`uv tool install claude-swap`, com as contas cadastradas (`cswap add` e `cswap login`).

O botão "Abrir no Desktop" usa o `cswap desktop` (experimental): abre uma janela do
Claude Desktop separada para a conta, com login próprio. Exige a instalação por
usuário, em `%LOCALAPPDATA%\AnthropicClaude\claude.exe`; a versão MSIX não serve.

## Compilar

    winget install Microsoft.DotNet.SDK.10
    dotnet run
    dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publicado

## Arquivos

- `CSwap.cs`: executa o `cswap` e lê o JSON dele.
- `Program.cs`: ícone da bandeja, atualização a cada 60 s, troca e opções.
- `Panel.cs`: o painel com as barras de uso.
