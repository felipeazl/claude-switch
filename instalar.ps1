# Instala o Troca Conta e o que ele precisa, sem administrador.
# Pode rodar de novo para atualizar.
# Textos sem acento de proposito: o PowerShell 5.1 le arquivos sem BOM como ANSI.

function Install-TrocaConta {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    $destino = Join-Path $env:LOCALAPPDATA 'Programs\TrocaConta'
    $temporario = $null

    function Passo($texto) { Write-Host "`n==> $texto" -ForegroundColor Cyan }
    function Existe($comando) { [bool](Get-Command $comando -ErrorAction SilentlyContinue) }
    function Confere($oque) { if ($LASTEXITCODE -ne 0) { throw "Falhou: $oque (codigo $LASTEXITCODE)." } }

    # Um programa recem-instalado so aparece no PATH do registro, nao no desta janela.
    function Atualiza-Path {
        $env:Path = @($env:Path,
            [Environment]::GetEnvironmentVariable('Path', 'Machine'),
            [Environment]::GetEnvironmentVariable('Path', 'User')) -join ';'
    }

    function Instala-Winget($id) {
        if (-not (Existe winget)) {
            throw "O winget nao foi encontrado. Instale o 'Instalador de Aplicativo' pela Microsoft Store e rode de novo."
        }
        winget install --id $id --exact --source winget --accept-source-agreements --accept-package-agreements
        Confere "instalar $id"
        Atualiza-Path
    }

    function Tem-Sdk {
        if (-not (Existe dotnet)) { return $false }
        [bool](dotnet --list-sdks | Where-Object { $_ -match '^(\d+)\.' -and [int]$Matches[1] -ge 10 })
    }

    try {
        Passo '1/5 uv (instala o cswap e o Python dele)'
        if (Existe uv) { Write-Host 'Ja instalado.' } else { Instala-Winget 'astral-sh.uv' }
        if (-not (Existe uv)) { throw 'O uv foi instalado, mas nao apareceu no PATH. Abra outro PowerShell e rode de novo.' }

        Passo '2/5 claude-swap (cswap)'
        uv tool install --upgrade claude-swap
        Confere 'instalar o claude-swap'
        uv tool update-shell
        Confere 'colocar o cswap no PATH'

        Passo '3/5 SDK do .NET 10 (compila o app)'
        if (Tem-Sdk) { Write-Host 'Ja instalado.' } else { Instala-Winget 'Microsoft.DotNet.SDK.10' }
        if (-not (Tem-Sdk)) { throw 'O SDK do .NET foi instalado, mas nao apareceu no PATH. Abra outro PowerShell e rode de novo.' }

        Passo '4/5 Troca Conta'
        if ($PSScriptRoot -and (Test-Path (Join-Path $PSScriptRoot 'TrocaConta.csproj'))) {
            $fonte = $PSScriptRoot
        } else {
            $temporario = Join-Path ([IO.Path]::GetTempPath()) ("TrocaConta-" + [Guid]::NewGuid().ToString('N'))
            New-Item -ItemType Directory $temporario | Out-Null
            $zip = Join-Path $temporario 'fonte.zip'
            Invoke-WebRequest -UseBasicParsing 'https://github.com/felipeazl/claude-switch/archive/refs/heads/main.zip' -OutFile $zip
            Expand-Archive $zip $temporario
            $fonte = Join-Path $temporario 'claude-switch-main'
        }
        # O Windows nao deixa substituir o .exe aberto.
        Get-Process TrocaConta -ErrorAction SilentlyContinue | Stop-Process -Force -PassThru | Wait-Process
        dotnet publish (Join-Path $fonte 'TrocaConta.csproj') -c Release --use-current-runtime --no-self-contained '-p:PublishSingleFile=true' -o $destino
        Confere 'compilar o Troca Conta'

        Passo '5/5 Atalho no menu Iniciar'
        $exe = Join-Path $destino 'TrocaConta.exe'
        $atalho = (New-Object -ComObject WScript.Shell).CreateShortcut(
            (Join-Path ([Environment]::GetFolderPath('Programs')) 'Troca Conta.lnk'))
        $atalho.TargetPath = $exe
        $atalho.WorkingDirectory = $destino
        $atalho.Save()
        Start-Process $exe

        Write-Host "`nPronto! O Troca Conta esta na bandeja, perto do relogio (veja tambem na setinha ^)." -ForegroundColor Green
        if (-not (Existe claude)) {
            Write-Warning 'O Claude Code nao foi encontrado. Instale-o e faca login: https://code.claude.com'
        }
        Write-Host 'Falta cadastrar as contas. Abra OUTRO PowerShell e rode:'
        Write-Host '  cswap add      # salva a conta em que o Claude Code esta logado'
        Write-Host '  cswap login    # adiciona a outra conta'
    } finally {
        if ($temporario) { Remove-Item -Recurse -Force $temporario -ErrorAction SilentlyContinue }
    }
}

Install-TrocaConta
