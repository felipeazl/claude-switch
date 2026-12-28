# Instala, atualiza e desinstala de verdade, com e sem janela. So para o GitHub Actions: mexe no registro e nas contas.
# Os cliques sao feitos pela automacao do Windows; as fotos das janelas ficam na pasta 'janelas'.
if (-not $env:GITHUB_ACTIONS) { throw 'Este teste altera a instalacao e as contas do cswap; rode so no GitHub Actions.' }
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
$chave = 'HKCU:\Software\ClaudeSwitch'
$antiga = 'HKCU:\Software\TrocaConta'
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$registro = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\ClaudeSwitch'
$tema = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'
$raiz = Split-Path $PSScriptRoot
$pasta = "$env:LOCALAPPDATA\Programs\ClaudeSwitch"
$bin = "$env:USERPROFILE\.local\bin"
$contas = "$env:USERPROFILE\.claude-swap-backup"
$fotos = "$raiz\janelas"
[void](New-Item $fotos -ItemType Directory -Force)

function Confere($oque, $obtido, $esperado) {
    if ($obtido -ne $esperado) { throw "${oque}: esperado '$esperado', veio '$obtido'." }
    Write-Host "OK: $oque = $obtido"
}
function Valor($caminho, $nome) { (Get-ItemProperty $caminho -Name $nome -ErrorAction SilentlyContinue).$nome }
function Roda($arquivo) {
    powershell -NoProfile -ExecutionPolicy Bypass -File $arquivo @args
    if ($LASTEXITCODE) { throw "$arquivo saiu com o codigo $LASTEXITCODE." }
}

$auto = [Windows.Automation.AutomationElement]
function Procura($de, $escopo, $propriedade, $valor) {
    $de.FindFirst($escopo, (New-Object Windows.Automation.PropertyCondition $propriedade, $valor))
}
function Espera($oque, $segundos, $acao) {
    $fim = (Get-Date).AddSeconds($segundos)
    while ((Get-Date) -lt $fim) { $achou = & $acao; if ($achou) { return $achou }; Start-Sleep -Milliseconds 200 }
    Fotografa 'falha' $null
    throw "Tempo esgotado: $oque."
}
function Abre($programa, $argumentos) {
    $script:processo = Start-Process $programa $argumentos -PassThru -RedirectStandardError "$env:TEMP\erro.txt"
    $script:janela = Espera 'janela' 60 {
        if ($processo.HasExited) { throw "A janela nao abriu: $(Get-Content "$env:TEMP\erro.txt" -Raw)" }
        $todas = $auto::RootElement.FindAll('Children', (New-Object Windows.Automation.PropertyCondition $auto::ProcessIdProperty, $processo.Id))
        $todas | Where-Object { $_.Current.Name -eq 'Claude Switch' } | Select-Object -First 1
    }
    Start-Sleep 1
}
function Peca($nome, $segundos = 5) { Espera $nome $segundos { Procura $janela 'Descendants' $auto::AutomationIdProperty $nome } }
function Clica($nome, $segundos = 5) { (Peca $nome $segundos).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }
function Texto($nome) { (Peca $nome).Current.Name }
# O botao do fim ja existe, sem texto, enquanto a janela trabalha.
function EsperaFim($texto, $segundos) {
    [void](Espera "botao '$texto'" $segundos { (Texto Acao) -eq $texto })
    Start-Sleep -Milliseconds 300
    Write-Host "OK: fim = $texto"
}
function Fotografa($nome, $de) {
    $area = if ($de) { $de.Current.BoundingRectangle } else { [Windows.Forms.Screen]::PrimaryScreen.Bounds }
    $foto = New-Object Drawing.Bitmap ([int]$area.Width), ([int]$area.Height)
    $grafico = [Drawing.Graphics]::FromImage($foto)
    $grafico.CopyFromScreen([int]$area.X, [int]$area.Y, 0, 0, $foto.Size)
    $foto.Save("$fotos\$nome.png")
    $grafico.Dispose(); $foto.Dispose()
}
function Fechou { if (-not $processo.WaitForExit(15000)) { throw 'A janela nao fechou.' }; Write-Host 'OK: janela fechada' }
Add-Type -AssemblyName System.Windows.Forms

Write-Host '--- Sem janela: quem vem do Troca Conta e escolhe portugues em um Windows em ingles'
[void](New-Item "$antiga\Nomes" -Force)
Set-ItemProperty $antiga AutoSwitch 1
Set-ItemProperty "$antiga\Nomes" 'ana@example.com' 'Ana'
if (-not (Test-Path $run)) { [void](New-Item $run -Force) }
Set-ItemProperty $run TrocaConta 'x'
Roda "$raiz\instalar.ps1" -Silencioso -Idioma pt
Confere 'idioma escolhido' (Valor $chave Language) 'pt'
Confere 'opcao migrada' (Valor $chave AutoSwitch) 1
Confere 'apelido migrado' (Valor "$chave\Nomes" 'ana@example.com') 'Ana'
Confere 'inicio com o Windows migrado' (Valor $run ClaudeSwitch) "`"$pasta\ClaudeSwitch.exe`""
Confere 'chave antiga removida' (Test-Path $antiga) $false
Confere 'uv baixado' (Test-Path "$bin\uv.exe") $true
& "$bin\cswap.exe" list --json | Out-Null
Confere 'cswap funciona' $LASTEXITCODE 0
Confere 'atalho' (Test-Path "$([Environment]::GetFolderPath('Programs'))\Claude Switch.lnk") $true
Confere 'versao na lista de aplicativos' (Valor $registro DisplayVersion) ([xml](Get-Content "$raiz\ClaudeSwitch.csproj")).SelectSingleNode('//Version').InnerText

Write-Host '--- Janela: atualizar com o app aberto, trocando o idioma e desligando o inicio com o Windows'
Set-ItemProperty $chave Language 'en'
Start-Process "$pasta\ClaudeSwitch.exe"
Abre powershell "-NoProfile -ExecutionPolicy Bypass -File `"$raiz\instalar.ps1`""
Confere 'idioma salvo na tela' (Texto Instalar) 'Install'
Fotografa 'instalar-en' $janela
(Peca Portugues).GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
Confere 'tela traduzida' (Texto Instalar) 'Instalar'
$ligado = (Peca Iniciar).GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern)
Confere 'inicio ligado, como estava' $ligado.Current.ToggleState 'On'
Fotografa 'instalar-pt' $janela
$ligado.Toggle()
Clica Instalar
Start-Sleep -Milliseconds 700
Fotografa 'instalando' $janela
EsperaFim 'Abrir o Claude Switch' 240
Fotografa 'instalado' $janela
Confere 'idioma trocado' (Valor $chave Language) 'pt'
Confere 'inicio com o Windows desligado' (Valor $run ClaudeSwitch) $null
Confere 'apelido mantido' (Valor "$chave\Nomes" 'ana@example.com') 'Ana'
Clica Acao
Fechou
Start-Sleep 4
Confere 'app abre' @(Get-Process ClaudeSwitch -ErrorAction SilentlyContinue).Count 1

Write-Host '--- Janela: desinstalar pela lista de aplicativos, mantendo as contas'
[void](New-Item "$contas\teste" -ItemType Directory -Force)
$comando = Valor $registro UninstallString
Abre ($comando -replace '^"([^"]+)".*', '$1') ($comando -replace '^"[^"]+" ', '')
Fotografa 'desinstalar' $janela
Clica Desinstalar
EsperaFim 'Fechar' 60
Fotografa 'desinstalado' $janela
Clica Acao
Fechou
Confere 'pasta removida' (Test-Path $pasta) $false
Confere 'opcoes removidas' (Test-Path $chave) $false
Confere 'saiu da lista de aplicativos' (Test-Path $registro) $false
Confere 'contas mantidas' (Test-Path "$contas\teste") $true
Confere 'cswap mantido' (Test-Path "$bin\cswap.exe") $true

Write-Host '--- Janela no tema escuro: um pacote com defeito mostra o erro, e tentar de novo conclui'
if (-not (Test-Path $tema)) { [void](New-Item $tema -Force) }
Set-ItemProperty $tema AppsUseLightTheme 0
$copia = "$env:TEMP\copia"
[void](New-Item "$copia\publicado" -ItemType Directory -Force)
Copy-Item "$raiz\instalar.ps1" $copia
Set-Content "$copia\publicado\ClaudeSwitch.zip" 'defeito'
Abre powershell "-NoProfile -ExecutionPolicy Bypass -File `"$copia\instalar.ps1`""
Fotografa 'instalar-escuro' $janela
Clica Instalar
EsperaFim 'Try again' 120
Fotografa 'erro' $janela
Copy-Item "$raiz\publicado\ClaudeSwitch.zip" "$copia\publicado" -Force
Clica Acao
Start-Sleep 1
EsperaFim 'Open Claude Switch' 120
Clica Fechar
Fechou
Confere 'idioma automatico' (Valor $chave Language) 'auto'
Confere 'inicia com o Windows' ([bool](Valor $run ClaudeSwitch)) $true

Write-Host '--- Sem janela: desinstalar apagando as contas'
Copy-Item "$pasta\desinstalar.ps1" "$copia\desinstalar.ps1"
Roda "$copia\desinstalar.ps1" -Silencioso -ApagarContas
Confere 'contas apagadas' (Test-Path $contas) $false
Confere 'cswap removido' (Test-Path "$bin\cswap.exe") $false
Confere 'inicio com o Windows removido' (Valor $run ClaudeSwitch) $null
Confere 'pasta removida' (Test-Path $pasta) $false

Write-Host '--- O comando do README (irm | iex) abre a janela, no PowerShell 5.1 e no 7'
Set-ItemProperty $tema AppsUseLightTheme 1
foreach ($shell in 'powershell', 'pwsh') {
    foreach ($arquivo in 'instalar', 'desinstalar') {
        Abre $shell "-NoProfile -Command `"Get-Content -Raw '$raiz\$arquivo.ps1' | iex`""
        Fotografa "$arquivo-$shell" $janela
        Clica Fechar
        Fechou
    }
}
