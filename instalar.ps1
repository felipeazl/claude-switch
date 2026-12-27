# Instala o Claude Switch e o que ele precisa, sem administrador.
# Pode rodar de novo para atualizar.
# Installs Claude Switch and what it needs, without admin rights. Run again to update.
# Textos sem acento de proposito: o PowerShell 5.1 le arquivos sem BOM como ANSI.

# O app se chamava Troca Conta; leva apelidos, opcoes e o restante para o nome novo.
function Migra-InstalacaoAntiga {
    param(
        [string]$NovaPasta,
        [string]$PastaAntiga,
        [string]$AtalhoAntigo,
        [string]$ChaveRun = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run',
        [string]$ChaveAntiga = 'HKCU:\Software\TrocaConta',
        [string]$ChaveNova = 'HKCU:\Software\ClaudeSwitch'
    )

    if (Test-Path -Path $ChaveRun) {
        $antigo = Get-ItemProperty -Path $ChaveRun -Name 'TrocaConta' -ErrorAction SilentlyContinue
        if ($null -ne $antigo) {
            $exe = Join-Path $NovaPasta 'ClaudeSwitch.exe'
            Set-ItemProperty -Path $ChaveRun -Name 'ClaudeSwitch' -Value ('"' + $exe + '"')
            Remove-ItemProperty -Path $ChaveRun -Name 'TrocaConta'
        }
    }

    if (Test-Path -Path $ChaveAntiga) {
        if (-not (Test-Path -Path $ChaveNova)) {
            Copy-Item -Path $ChaveAntiga -Destination $ChaveNova -Recurse
        }
        if (Test-Path -Path $ChaveNova) {
            Remove-Item -Path $ChaveAntiga -Recurse -Force
        }
    }

    if (Test-Path -Path $AtalhoAntigo) {
        Remove-Item -Path $AtalhoAntigo -Force
    }

    if (Test-Path -Path $PastaAntiga) {
        Remove-Item -Path $PastaAntiga -Recurse -Force
    }
}

# Pergunta o idioma so na primeira vez; ao atualizar, vale a escolha salva.
function Escolhe-Idioma {
    param([string]$Chave = 'HKCU:\Software\ClaudeSwitch')

    $salvo = (Get-ItemProperty -Path $Chave -Name 'Language' -ErrorAction SilentlyContinue).Language
    if ($salvo -in @('auto', 'pt', 'en')) { return $salvo }

    Write-Host "`nIdioma / Language" -ForegroundColor Cyan
    Write-Host '  [Enter] O mesmo do Windows / Same as Windows'
    Write-Host '  [1] Portugues'
    Write-Host '  [2] English'
    while ($true) {
        # Sem um terminal para responder, fica o idioma do Windows.
        try { $resposta = Read-Host '>' } catch { return 'auto' }
        switch ("$resposta".Trim()) {
            '' { return 'auto' }
            '1' { return 'pt' }
            '2' { return 'en' }
        }
        Write-Host 'Digite 1, 2 ou Enter. / Type 1, 2 or Enter.'
    }
}

# So depois da migracao: se a chave nova ja existir, a migracao descarta os dados da antiga.
function Salva-Idioma {
    param([string]$Idioma, [string]$Chave = 'HKCU:\Software\ClaudeSwitch')

    # New-Item -Force esvaziaria uma chave que ja existe.
    if (-not (Test-Path -Path $Chave)) { New-Item -Path $Chave | Out-Null }
    Set-ItemProperty -Path $Chave -Name 'Language' -Value $Idioma
}

function Install-ClaudeSwitch {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    $destino = Join-Path $env:LOCALAPPDATA 'Programs\ClaudeSwitch'
    $temporario = $null

    $idioma = Escolhe-Idioma
    $emPortugues = $idioma -eq 'pt' -or ($idioma -eq 'auto' -and (Get-UICulture).TwoLetterISOLanguageName -eq 'pt')
    function T($pt, $en) { if ($emPortugues) { $pt } else { $en } }

    function Passo($texto) { Write-Host "`n==> $texto" -ForegroundColor Cyan }
    function Existe($comando) { [bool](Get-Command $comando -ErrorAction SilentlyContinue) }
    function Confere($oque) { if ($LASTEXITCODE -ne 0) { throw (T "Falhou: $oque (codigo $LASTEXITCODE)." "Failed: $oque (code $LASTEXITCODE).") } }

    # Um programa recem-instalado so aparece no PATH do registro, nao no desta janela.
    function Atualiza-Path {
        $env:Path = @($env:Path,
            [Environment]::GetEnvironmentVariable('Path', 'Machine'),
            [Environment]::GetEnvironmentVariable('Path', 'User')) -join ';'
    }

    function Instala-Winget($id) {
        if (-not (Existe winget)) {
            throw (T "O winget nao foi encontrado. Instale o 'Instalador de Aplicativo' pela Microsoft Store e rode de novo." `
                "winget was not found. Install 'App Installer' from the Microsoft Store and run this again.")
        }
        winget install --id $id --exact --source winget --accept-source-agreements --accept-package-agreements
        Confere (T "instalar $id" "install $id")
        Atualiza-Path
    }

    function Tem-Sdk {
        if (-not (Existe dotnet)) { return $false }
        [bool](dotnet --list-sdks | Where-Object { $_ -match '^(\d+)\.' -and [int]$Matches[1] -ge 10 })
    }

    try {
        Passo (T '1/5 uv (instala o cswap e o Python dele)' '1/5 uv (installs cswap and its Python)')
        if (Existe uv) { Write-Host (T 'Ja instalado.' 'Already installed.') } else { Instala-Winget 'astral-sh.uv' }
        if (-not (Existe uv)) { throw (T 'O uv foi instalado, mas nao apareceu no PATH. Abra outro PowerShell e rode de novo.' `
                'uv was installed but is not in the PATH yet. Open another PowerShell and run this again.') }

        Passo '2/5 claude-swap (cswap)'
        uv tool install --upgrade claude-swap
        Confere (T 'instalar o claude-swap' 'install claude-swap')
        uv tool update-shell
        Confere (T 'colocar o cswap no PATH' 'add cswap to the PATH')

        Passo (T '3/5 SDK do .NET 10 (compila o app)' '3/5 .NET 10 SDK (builds the app)')
        if (Tem-Sdk) { Write-Host (T 'Ja instalado.' 'Already installed.') } else { Instala-Winget 'Microsoft.DotNet.SDK.10' }
        if (-not (Tem-Sdk)) { throw (T 'O SDK do .NET foi instalado, mas nao apareceu no PATH. Abra outro PowerShell e rode de novo.' `
                'The .NET SDK was installed but is not in the PATH yet. Open another PowerShell and run this again.') }

        Passo '4/5 Claude Switch'
        if ($PSScriptRoot -and (Test-Path (Join-Path $PSScriptRoot 'ClaudeSwitch.csproj'))) {
            $fonte = $PSScriptRoot
        } else {
            $temporario = Join-Path ([IO.Path]::GetTempPath()) ("ClaudeSwitch-" + [Guid]::NewGuid().ToString('N'))
            New-Item -ItemType Directory $temporario | Out-Null
            $zip = Join-Path $temporario 'fonte.zip'
            Invoke-WebRequest -UseBasicParsing 'https://github.com/felipeazl/claude-switch/archive/refs/heads/main.zip' -OutFile $zip
            Expand-Archive $zip $temporario
            $fonte = Join-Path $temporario 'claude-switch-main'
        }
        # O Windows nao deixa substituir o .exe aberto.
        foreach ($nome in @('ClaudeSwitch', 'TrocaConta')) {
            Get-Process -Name $nome -ErrorAction SilentlyContinue | Stop-Process -Force -PassThru | Wait-Process
        }
        dotnet publish (Join-Path $fonte 'ClaudeSwitch.csproj') -c Release --use-current-runtime --no-self-contained '-p:PublishSingleFile=true' -o $destino
        Confere (T 'compilar o Claude Switch' 'build Claude Switch')

        # So depois de compilar: leva a instalacao antiga para o nome novo.
        $pastaAntiga = Join-Path $env:LOCALAPPDATA 'Programs\TrocaConta'
        $atalhoAntigo = Join-Path ([Environment]::GetFolderPath('Programs')) 'Troca Conta.lnk'
        Migra-InstalacaoAntiga -NovaPasta $destino -PastaAntiga $pastaAntiga -AtalhoAntigo $atalhoAntigo
        Salva-Idioma -Idioma $idioma

        Passo (T '5/5 Atalho no menu Iniciar' '5/5 Start menu shortcut')
        $exe = Join-Path $destino 'ClaudeSwitch.exe'
        $atalho = (New-Object -ComObject WScript.Shell).CreateShortcut(
            (Join-Path ([Environment]::GetFolderPath('Programs')) 'Claude Switch.lnk'))
        $atalho.TargetPath = $exe
        $atalho.WorkingDirectory = $destino
        $atalho.Save()
        Start-Process $exe -ArgumentList '--abrir'

        Write-Host (T "`nPronto! O Claude Switch esta na bandeja, perto do relogio (veja tambem na setinha ^)." `
            "`nDone! Claude Switch is in the tray, near the clock (also check the ^ arrow).") -ForegroundColor Green
        if (-not (Existe claude)) {
            Write-Warning (T 'O Claude Code nao foi encontrado. Instale-o e faca login: https://code.claude.com' `
                'Claude Code was not found. Install it and sign in: https://code.claude.com')
        }
        Write-Host (T 'Cadastre as contas pelo painel do app. Voce ja pode fechar esta janela.' `
            'Add your accounts from the app panel. You can close this window now.')
    } finally {
        if ($temporario) { Remove-Item -Recurse -Force $temporario -ErrorAction SilentlyContinue }
    }
}

Install-ClaudeSwitch
