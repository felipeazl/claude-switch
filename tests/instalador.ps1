# Instala, atualiza e desinstala de verdade. So para o GitHub Actions: mexe no registro e nas contas do usuario.
if (-not $env:GITHUB_ACTIONS) { throw 'Este teste altera a instalacao e as contas do cswap; rode so no GitHub Actions.' }
$ErrorActionPreference = 'Stop'
$chave = 'HKCU:\Software\ClaudeSwitch'
$antiga = 'HKCU:\Software\TrocaConta'
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$raiz = Split-Path $PSScriptRoot
$pasta = "$env:LOCALAPPDATA\Programs\ClaudeSwitch"
$bin = "$env:USERPROFILE\.local\bin"
$contas = "$env:USERPROFILE\.claude-swap-backup"

function Roda($programa, $opcoes) {
    $processo = Start-Process $programa -ArgumentList $opcoes -PassThru
    if (-not $processo.WaitForExit(240000)) { throw "$programa nao terminou." }
    $processo.ExitCode
}
function Instala($opcoes) {
    $log = "$env:TEMP\instalador.log"
    $codigo = Roda "$raiz\publicado\ClaudeSwitch-Setup.exe" (@('/VERYSILENT', '/SUPPRESSMSGBOXES', "/LOG=$log") + $opcoes)
    if ($codigo -ne 0) { Get-Content $log -Tail 60 | Write-Host; throw "O instalador saiu com o codigo $codigo." }
}
function Desinstala($opcoes) {
    [void](Roda "$pasta\unins000.exe" (@('/VERYSILENT', '/SUPPRESSMSGBOXES') + $opcoes))
    # O desinstalador continua em uma copia temporaria depois que o primeiro processo sai.
    for ($i = 0; $i -lt 60 -and (Test-Path "$pasta\unins000.exe"); $i++) { Start-Sleep 1 }
}
function Confere($oque, $obtido, $esperado) {
    if ($obtido -ne $esperado) { throw "${oque}: esperado '$esperado', veio '$obtido'." }
    Write-Host "OK: $oque = $obtido"
}
function Valor($caminho, $nome) { (Get-ItemProperty $caminho -Name $nome -ErrorAction SilentlyContinue).$nome }

Write-Host '--- Quem vem do Troca Conta e escolhe portugues em um Windows em ingles'
New-Item "$antiga\Nomes" -Force | Out-Null
Set-ItemProperty $antiga AutoSwitch 1
Set-ItemProperty "$antiga\Nomes" 'ana@example.com' 'Ana'
Set-ItemProperty $run TrocaConta 'x'
Instala '/LANG=pt'
Confere 'idioma escolhido' (Valor $chave Language) 'pt'
Confere 'opcao migrada' (Valor $chave AutoSwitch) 1
Confere 'apelido migrado' (Valor "$chave\Nomes" 'ana@example.com') 'Ana'
Confere 'inicio com o Windows migrado' (Valor $run ClaudeSwitch) "`"$pasta\ClaudeSwitch.exe`""
Confere 'chave antiga removida' (Test-Path $antiga) $false
Confere 'uv baixado' (Test-Path "$bin\uv.exe") $true
& "$bin\cswap.exe" list --json | Out-Null
Confere 'cswap funciona' $LASTEXITCODE 0
Confere 'atalho' (Test-Path "$([Environment]::GetFolderPath('Programs'))\Claude Switch.lnk") $true
Start-Process "$pasta\ClaudeSwitch.exe" '--abrir'
Start-Sleep 5
Confere 'app abre' @(Get-Process ClaudeSwitch -ErrorAction SilentlyContinue).Count 1

Write-Host '--- Atualizar com o app aberto, depois de mudar as opcoes nele'
Set-ItemProperty $chave Language 'en'
Remove-ItemProperty $run ClaudeSwitch
Instala @()
Confere 'idioma mantido' (Valor $chave Language) 'en'
Confere 'inicio com o Windows mantido' (Valor $run ClaudeSwitch) $null
Confere 'apelido mantido' (Valor "$chave\Nomes" 'ana@example.com') 'Ana'

Write-Host '--- Desinstalar mantem as contas'
New-Item "$contas\teste" -ItemType Directory -Force | Out-Null
Desinstala @()
Confere 'app removido' (Test-Path "$pasta\ClaudeSwitch.exe") $false
Confere 'opcoes removidas' (Test-Path $chave) $false
Confere 'contas mantidas' (Test-Path "$contas\teste") $true
Confere 'cswap mantido' (Test-Path "$bin\cswap.exe") $true

Write-Host '--- Primeira instalacao aceitando o idioma do Windows, e desinstalar apagando as contas'
Instala @()
Confere 'idioma automatico' (Valor $chave Language) 'auto'
Confere 'inicia com o Windows' ([bool](Valor $run ClaudeSwitch)) $true
Desinstala '/APAGARCONTAS=1'
Confere 'contas apagadas' (Test-Path $contas) $false
Confere 'cswap removido' (Test-Path "$bin\cswap.exe") $false
Confere 'inicio com o Windows removido' (Valor $run ClaudeSwitch) $null

Write-Host '--- O comando do README abre a janela'
powershell -NoProfile -ExecutionPolicy Bypass -File "$raiz\instalar.ps1"
Start-Sleep 5
Confere 'janela aberta' ([bool](Get-Process ClaudeSwitch-Setup -ErrorAction SilentlyContinue)) $true
Get-Process ClaudeSwitch-Setup* | Stop-Process -Force
