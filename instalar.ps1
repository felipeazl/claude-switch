# Baixa e abre o instalador do Claude Switch. Rode de novo para atualizar.
# Downloads and opens the Claude Switch installer. Run again to update.
# Textos sem acento de proposito: o PowerShell 5.1 le arquivos sem BOM como ANSI.

function Install-ClaudeSwitch {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    $url = 'https://github.com/felipeazl/claude-switch/releases/latest/download/ClaudeSwitch-Setup.exe'

    # Ao atualizar, o idioma ja escolhido vale e o instalador nao pergunta de novo.
    $idioma = (Get-ItemProperty 'HKCU:\Software\ClaudeSwitch' -Name Language -ErrorAction SilentlyContinue).Language
    $doWindows = if ((Get-UICulture).TwoLetterISOLanguageName -eq 'pt') { 'pt' } else { 'en' }
    $opcoes = @()
    if ($idioma -eq 'auto') { $opcoes = @("/LANG=$doWindows") }
    if ($idioma -in @('pt', 'en')) { $opcoes = @("/LANG=$idioma") }
    $emPortugues = $idioma -eq 'pt' -or ($idioma -ne 'en' -and $doWindows -eq 'pt')

    # Em uma copia do repositorio, usa o instalador compilado nela.
    $instalador = if ($PSScriptRoot) { Join-Path $PSScriptRoot 'publicado\ClaudeSwitch-Setup.exe' }
    if (-not $instalador -or -not (Test-Path $instalador)) {
        $instalador = Join-Path ([IO.Path]::GetTempPath()) 'ClaudeSwitch-Setup.exe'
        Write-Host $(if ($emPortugues) { 'Baixando o instalador...' } else { 'Downloading the installer...' })
        [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
        try { Invoke-WebRequest -UseBasicParsing $url -OutFile $instalador }
        catch {
            throw $(if ($emPortugues) { "Nao foi possivel baixar o instalador: $_" } else { "Could not download the installer: $_" })
        }
    }

    $janela = @{ FilePath = $instalador }
    if ($opcoes) { $janela.ArgumentList = $opcoes }
    Start-Process @janela
    Write-Host $(if ($emPortugues) { 'Continue na janela do instalador. Voce ja pode fechar esta.' } else { 'Continue in the installer window. You can close this one.' })
}

Install-ClaudeSwitch
