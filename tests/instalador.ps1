# Instala de verdade e confere o idioma e a migracao. So para o GitHub Actions: mexe no registro do usuario.
if (-not $env:GITHUB_ACTIONS) { throw 'Este teste altera o registro e a instalacao do app; rode so no GitHub Actions.' }
$ErrorActionPreference = 'Stop'
$chave = 'HKCU:\Software\ClaudeSwitch'
$antiga = 'HKCU:\Software\TrocaConta'
$instalador = Join-Path $PSScriptRoot '..\instalar.ps1'

function Instala($resposta) {
    # PowerShell 5.1, o que vem no Windows.
    $saida = ($resposta | powershell -NoProfile -ExecutionPolicy Bypass -File $instalador | Out-String)
    if ($LASTEXITCODE -ne 0) { throw "O instalador falhou:`n$saida" }
    Write-Host $saida
    $saida
}
function Confere($oque, $obtido, $esperado) {
    if ($obtido -ne $esperado) { throw "${oque}: esperado '$esperado', veio '$obtido'." }
    Write-Host "OK: $oque = $obtido"
}

# Quem vem do Troca Conta escolhe ingles e nao perde opcoes nem apelidos.
New-Item "$antiga\Nomes" -Force | Out-Null
Set-ItemProperty $antiga AutoSwitch 1
Set-ItemProperty "$antiga\Nomes" 'ana@example.com' 'Ana'
$saida = Instala '2'
Confere 'pergunta na primeira vez' ($saida -match 'Idioma / Language') $true
Confere 'mensagens em ingles' ($saida -match 'Done! Claude Switch') $true
Confere 'idioma' (Get-ItemProperty $chave).Language 'en'
Confere 'opcao migrada' (Get-ItemProperty $chave).AutoSwitch 1
Confere 'apelido migrado' (Get-ItemProperty "$chave\Nomes").'ana@example.com' 'Ana'
Confere 'chave antiga removida' (Test-Path $antiga) $false
Start-Sleep 5
Confere 'app aberto' ([bool](Get-Process ClaudeSwitch -ErrorAction SilentlyContinue)) $true

# Ao atualizar, nao pergunta de novo.
Set-ItemProperty $chave Language 'pt'
$saida = Instala '2'
Confere 'sem pergunta ao atualizar' ($saida -match 'Idioma / Language') $false
Confere 'mensagens em portugues' ($saida -match 'Pronto! O Claude Switch') $true
Confere 'idioma mantido' (Get-ItemProperty $chave).Language 'pt'
Confere 'apelido mantido' (Get-ItemProperty "$chave\Nomes").'ana@example.com' 'Ana'
Get-Process ClaudeSwitch -ErrorAction SilentlyContinue | Stop-Process -Force
