# Instala o Claude Switch em uma janela, sem administrador. Rode de novo para atualizar.
# Installs Claude Switch in a window, without admin rights. Run again to update.
#
# Para instalar sem janela / without a window:
#   .\instalar.ps1 -Silencioso [-Idioma pt|en] [-Iniciar 1|0]
param([switch]$Silencioso, [string]$Idioma, [string]$Iniciar)

function Install-ClaudeSwitch([bool]$SemJanela, [string]$IdiomaPedido, [string]$IniciarPedido) {
    $ErrorActionPreference = 'Stop'
    $chave = 'HKCU:\Software\ClaudeSwitch'
    $chaveAntiga = 'HKCU:\Software\TrocaConta'
    $run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
    function Valor($Caminho, $Nome) { (Get-ItemProperty $Caminho -Name $Nome -ErrorAction SilentlyContinue).$Nome }

    $textos = @{
        pt = @{
            Subtitulo = 'Instala&ccedil;&atilde;o'
            Idioma = 'Idioma'
            Iniciar = 'Iniciar com o Windows'
            Instalar = 'Instalar'
            Uv = 'Preparar o instalador do cswap (uv)'
            Cswap = 'Instalar o cswap, que guarda as contas'
            App = 'Instalar o Claude Switch'
            Pronto = 'Tudo pronto!'
            Bandeja = 'O app fica na bandeja, perto do rel&oacute;gio. Se n&atilde;o aparecer, procure na setinha ^.'
            SemClaude = 'O Claude Code n&atilde;o foi encontrado. Instale-o e fa&ccedil;a login: https://code.claude.com'
            Abrir = 'Abrir o Claude Switch'
            Falhou = 'N&atilde;o foi poss&iacute;vel concluir'
            Conselho = 'Confira a internet e tente de novo.'
            DeNovo = 'Tentar de novo'
        }
        en = @{
            Subtitulo = 'Installation'
            Idioma = 'Language'
            Iniciar = 'Start with Windows'
            Instalar = 'Install'
            Uv = 'Prepare the cswap installer (uv)'
            Cswap = 'Install cswap, which stores the accounts'
            App = 'Install Claude Switch'
            Pronto = 'All set!'
            Bandeja = 'The app stays in the tray, near the clock. If you don&apos;t see it, look under the ^ arrow.'
            SemClaude = 'Claude Code was not found. Install it and sign in: https://code.claude.com'
            Abrir = 'Open Claude Switch'
            Falhou = 'Could not finish'
            Conselho = 'Check your internet connection and try again.'
            DeNovo = 'Try again'
        }
    }

    # O idioma salvo vale; sem ele, o do Windows. Qualquer um que nao seja portugues vira ingles.
    $salvo = Valor $chave Language
    $sugerido = if ($salvo -in 'pt', 'en') { $salvo } elseif ((Get-UICulture).TwoLetterISOLanguageName -eq 'pt') { 'pt' } else { 'en' }
    # Ligado na primeira vez; ao atualizar, como ja estava.
    $inicia = if ($IniciarPedido) { $IniciarPedido -eq '1' }
        elseif (Test-Path $chave) { [bool](Valor $run ClaudeSwitch) }
        elseif (Test-Path $chaveAntiga) { [bool](Valor $run TrocaConta) }
        else { $true }

    $tela = @{ Idioma = $(if ($IdiomaPedido -in 'pt', 'en') { $IdiomaPedido } else { $sugerido }); Trabalhando = $false; Volta = 0; Tarefa = $null }
    $estado = [hashtable]::Synchronized(@{ Passo = 0; Porcento = -1; Detalhe = ''; Erro = $null; Fim = $false })
    $pacoteLocal = if ($PSScriptRoot) { Join-Path $PSScriptRoot 'publicado\ClaudeSwitch.zip' }
    $opcoes = @{
        Pasta = "$env:LOCALAPPDATA\Programs\ClaudeSwitch"
        # Em uma copia do repositorio, usa o pacote compilado nela.
        PacoteLocal = $(if ($pacoteLocal -and (Test-Path $pacoteLocal)) { $pacoteLocal })
        Idioma = $null
        Iniciar = $inicia
    }

    $trabalho = {
        param($estado, $opcoes)
        $ErrorActionPreference = 'Stop'
        $repositorio = 'https://github.com/felipeazl/claude-switch'
        # Para trocar a versao do uv, troque tambem o hash (o .sha256 publicado junto do .zip).
        $uvZip = 'https://github.com/astral-sh/uv/releases/download/0.14.0/uv-x86_64-pc-windows-msvc.zip'
        $uvHash = '4599e5fcab7f4eb1c1524c2ead0a95f825971b5d32015cdc22477193b4b7e27f'
        $chave = 'HKCU:\Software\ClaudeSwitch'
        $chaveAntiga = 'HKCU:\Software\TrocaConta'
        $run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
        $registro = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\ClaudeSwitch'
        $menu = [Environment]::GetFolderPath('Programs')
        $temp = Join-Path ([IO.Path]::GetTempPath()) "ClaudeSwitch-$([Guid]::NewGuid().ToString('N'))"

        # Mostra na janela cada linha que o programa escreve.
        function Executa([string]$Programa, [string[]]$Parametros) {
            $ErrorActionPreference = 'Continue'
            $linhas = @(& $Programa @Parametros 2>&1 | ForEach-Object {
                $linha = "$_".Trim()
                if ($linha) { $estado.Detalhe = $linha; $linha }
            })
            # O codigo vai sempre junto: sem texto no erro, a janela diria que deu certo.
            if ($LASTEXITCODE) { throw ((@("$(Split-Path $Programa -Leaf): $LASTEXITCODE") + @($linhas | Select-Object -Last 3)) -join "`n") }
        }
        function Acha([string]$Programa) {
            $pastas = "$env:USERPROFILE\.local\bin", "$env:LOCALAPPDATA\Microsoft\WinGet\Links"
            foreach ($pasta in $pastas) { if (Test-Path "$pasta\$Programa") { return "$pasta\$Programa" } }
            (Get-Command $Programa -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1).Source
        }
        function Fecha-App {
            $abertos = @(Get-Process ClaudeSwitch, TrocaConta -ErrorAction SilentlyContinue)
            $abertos | Stop-Process -Force -ErrorAction SilentlyContinue
            foreach ($processo in $abertos) { [void]$processo.WaitForExit(10000) }
        }

        function Baixa([string]$Url, [string]$Destino) {
            [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
            $estado.Detalhe = $Url
            $resposta = [Net.WebRequest]::Create($Url).GetResponse()
            $entrada = $resposta.GetResponseStream()
            $saida = [IO.File]::Create($Destino)
            try {
                $bloco = New-Object byte[] 131072
                $feito = 0
                while (($lido = $entrada.Read($bloco, 0, $bloco.Length)) -gt 0) {
                    $saida.Write($bloco, 0, $lido)
                    $feito += $lido
                    if ($resposta.ContentLength -gt 0) { $estado.Porcento = 100 * $feito / $resposta.ContentLength }
                }
            } finally { $saida.Dispose(); $entrada.Dispose(); $resposta.Dispose() }
            if ($resposta.ContentLength -gt 0 -and $feito -ne $resposta.ContentLength) { throw "Download: $feito / $($resposta.ContentLength) bytes" }
            $estado.Porcento = -1
        }
        function Extrai([string]$Zip, [string]$Destino) {
            Add-Type -AssemblyName System.IO.Compression.FileSystem
            [IO.Compression.ZipFile]::ExtractToDirectory($Zip, $Destino)
        }

        try {
            [void](New-Item $temp -ItemType Directory)

            $estado.Passo = 0
            if (-not (Acha 'uv.exe')) {
                Baixa $uvZip "$temp\uv.zip"
                if ((Get-FileHash "$temp\uv.zip" -Algorithm SHA256).Hash -ne $uvHash) { throw 'uv: SHA-256' }
                Extrai "$temp\uv.zip" "$temp\uv"
                [void](New-Item "$env:USERPROFILE\.local\bin" -ItemType Directory -Force)
                Copy-Item "$temp\uv\*.exe" "$env:USERPROFILE\.local\bin" -Force
            }

            # O app usa o cswap o tempo todo; aberto, atrapalharia a atualizacao dos dois.
            Fecha-App
            $estado.Passo = 1
            $uv = Acha 'uv.exe'
            Executa $uv 'tool', 'install', '--upgrade', 'claude-swap'
            Executa $uv 'tool', 'update-shell'

            $estado.Passo = 2
            $pacote = $opcoes.PacoteLocal
            if (-not $pacote) {
                $pacote = "$temp\app.zip"
                Baixa "$repositorio/releases/latest/download/ClaudeSwitch.zip" $pacote
            }
            Extrai $pacote "$temp\app"
            Fecha-App
            [void](New-Item $opcoes.Pasta -ItemType Directory -Force)
            $exe = Join-Path $opcoes.Pasta 'ClaudeSwitch.exe'
            Copy-Item "$temp\app\*" $opcoes.Pasta -Recurse -Force
            Remove-Item (Join-Path $opcoes.Pasta 'ClaudeSwitch.pdb') -ErrorAction SilentlyContinue

            # O app se chamava Troca Conta; leva apelidos e opcoes para o nome novo.
            # Vem antes de salvar as opcoes: so copia se a chave nova ainda nao existir.
            if (Test-Path $chaveAntiga) {
                if (-not (Test-Path $chave)) { Copy-Item $chaveAntiga $chave -Recurse }
                Remove-Item $chaveAntiga -Recurse -Force
            }
            Remove-ItemProperty $run TrocaConta -ErrorAction SilentlyContinue
            foreach ($antigo in "$menu\Troca Conta.lnk", "$env:LOCALAPPDATA\Programs\TrocaConta") {
                if (Test-Path $antigo) { Remove-Item $antigo -Recurse -Force }
            }

            if (-not (Test-Path $chave)) { [void](New-Item $chave -Force) }
            if ($opcoes.Idioma) { Set-ItemProperty $chave Language $opcoes.Idioma }
            if (-not (Test-Path $run)) { [void](New-Item $run -Force) }
            if ($opcoes.Iniciar) { Set-ItemProperty $run ClaudeSwitch "`"$exe`"" }
            else { Remove-ItemProperty $run ClaudeSwitch -ErrorAction SilentlyContinue }

            $atalho = (New-Object -ComObject WScript.Shell).CreateShortcut("$menu\Claude Switch.lnk")
            $atalho.TargetPath = $exe
            $atalho.WorkingDirectory = $opcoes.Pasta
            $atalho.Save()

            # Aparece na lista de aplicativos do Windows, que abre o desinstalar.ps1.
            $desinstala = "`"$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe`" -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$($opcoes.Pasta)\desinstalar.ps1`""
            [void](New-Item $registro -Force)
            Set-ItemProperty $registro DisplayName 'Claude Switch'
            Set-ItemProperty $registro DisplayVersion ([Diagnostics.FileVersionInfo]::GetVersionInfo($exe).ProductVersion -split '\+')[0]
            Set-ItemProperty $registro DisplayIcon $exe
            Set-ItemProperty $registro Publisher 'felipeazl'
            Set-ItemProperty $registro URLInfoAbout $repositorio
            Set-ItemProperty $registro InstallLocation $opcoes.Pasta
            Set-ItemProperty $registro UninstallString $desinstala
            Set-ItemProperty $registro QuietUninstallString "$desinstala -Silencioso"
            Set-ItemProperty $registro EstimatedSize ([int]((Get-Item $exe).Length / 1KB))
            Set-ItemProperty $registro NoModify 1
            Set-ItemProperty $registro NoRepair 1
            $estado.Passo = 3
        } catch {
            $estado.Erro = "$($_.Exception.Message)"
        } finally {
            Remove-Item $temp -Recurse -Force -ErrorAction SilentlyContinue
            $estado.Fim = $true
        }
    }

    # So vira escolha fixa o idioma que a pessoa mudou; aceitar o sugerido mantem o que ja valia.
    function Guarda-Idioma {
        $opcoes.Idioma = if ($tela.Idioma -ne $sugerido) { $tela.Idioma } elseif (-not $salvo) { 'auto' }
    }

    if ($SemJanela) {
        Guarda-Idioma
        & $trabalho $estado $opcoes
        if ($estado.Erro) { throw $estado.Erro }
        return
    }

    # --- Janela (esta parte e igual no instalar.ps1 e no desinstalar.ps1) ---

    # Acentos como &atilde; porque o PowerShell 5.1 le arquivos sem BOM como ANSI.
    function T([string]$Nome) { [Net.WebUtility]::HtmlDecode($textos[$tela.Idioma][$Nome]) }

    function Nova-Janela([string]$Conteudo) {
        Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
        $xaml = @'
<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Claude Switch" Width="460" SizeToContent="Height" WindowStartupLocation="CenterScreen" ResizeMode="CanMinimize"
        WindowStyle="None" AllowsTransparency="True" Background="Transparent" UseLayoutRounding="True"
        FontFamily="Segoe UI" FontSize="14" Foreground="{DynamicResource Texto}">
  <Window.Resources>
    <DrawingImage x:Key="Logo">
      <DrawingImage.Drawing>
        <DrawingGroup>
          <DrawingGroup.ClipGeometry><RectangleGeometry Rect="0,0,32,32" RadiusX="8" RadiusY="8"/></DrawingGroup.ClipGeometry>
          <GeometryDrawing Brush="#D97757"><GeometryDrawing.Geometry><RectangleGeometry Rect="0,0,32,32"/></GeometryDrawing.Geometry></GeometryDrawing>
          <GeometryDrawing Brush="#8E452E"><GeometryDrawing.Geometry><RectangleGeometry Rect="0,26,32,6"/></GeometryDrawing.Geometry></GeometryDrawing>
          <GeometryDrawing Geometry="M8.8,8 L16,14.4 L8.8,20.8 M17,20.8 L23.2,20.8">
            <GeometryDrawing.Pen><Pen Brush="White" Thickness="3" StartLineCap="Round" EndLineCap="Round" LineJoin="Round"/></GeometryDrawing.Pen>
          </GeometryDrawing>
        </DrawingGroup>
      </DrawingImage.Drawing>
    </DrawingImage>
    <Style TargetType="Button">
      <Setter Property="Foreground" Value="{DynamicResource Texto}"/>
      <Setter Property="Background" Value="{DynamicResource Realce}"/>
      <Setter Property="Padding" Value="18,9"/>
      <Setter Property="Cursor" Value="Hand"/>
      <Setter Property="Template">
        <Setter.Value>
          <ControlTemplate TargetType="Button">
            <Border x:Name="Fundo" Background="{TemplateBinding Background}" CornerRadius="8" Padding="{TemplateBinding Padding}">
              <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Fundo" Property="Opacity" Value="0.85"/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style x:Key="Principal" TargetType="Button" BasedOn="{StaticResource {x:Type Button}}">
      <Setter Property="Background" Value="#B4532F"/>
      <Setter Property="Foreground" Value="White"/>
      <Setter Property="FontWeight" Value="SemiBold"/>
    </Style>
    <Style TargetType="CheckBox">
      <Setter Property="Cursor" Value="Hand"/>
      <Setter Property="Foreground" Value="{DynamicResource Texto}"/>
      <Setter Property="Template">
        <Setter.Value>
          <ControlTemplate TargetType="CheckBox">
            <Grid Background="Transparent">
              <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width="Auto"/></Grid.ColumnDefinitions>
              <ContentPresenter VerticalAlignment="Center" Margin="0,0,16,0"/>
              <Border x:Name="Trilho" Grid.Column="1" Width="36" Height="20" CornerRadius="10" Background="{DynamicResource Suave}" VerticalAlignment="Center">
                <Ellipse x:Name="Bola" Width="14" Height="14" Fill="{DynamicResource Fundo}" HorizontalAlignment="Left" Margin="3,0"/>
              </Border>
            </Grid>
            <ControlTemplate.Triggers>
              <Trigger Property="IsChecked" Value="True">
                <Setter TargetName="Trilho" Property="Background" Value="#D97757"/>
                <Setter TargetName="Bola" Property="HorizontalAlignment" Value="Right"/>
                <Setter TargetName="Bola" Property="Fill" Value="White"/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
    <Style TargetType="RadioButton">
      <Setter Property="Cursor" Value="Hand"/>
      <Setter Property="Foreground" Value="{DynamicResource Suave}"/>
      <Setter Property="Template">
        <Setter.Value>
          <ControlTemplate TargetType="RadioButton">
            <Border x:Name="Fundo" Background="Transparent" CornerRadius="6" Padding="12,5"><ContentPresenter/></Border>
            <ControlTemplate.Triggers>
              <Trigger Property="IsChecked" Value="True">
                <Setter TargetName="Fundo" Property="Background" Value="{DynamicResource Cartao}"/>
                <Setter Property="Foreground" Value="{DynamicResource Texto}"/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Style>
  </Window.Resources>
  <Border Margin="14" CornerRadius="14" Background="{DynamicResource Fundo}" BorderBrush="{DynamicResource Borda}" BorderThickness="1">
    <Border.Effect><DropShadowEffect BlurRadius="14" ShadowDepth="2" Opacity="0.3"/></Border.Effect>
    <StackPanel Margin="24,20,24,24">
      <Grid x:Name="Topo" Background="Transparent" Margin="0,0,0,18">
        <Grid.ColumnDefinitions><ColumnDefinition Width="Auto"/><ColumnDefinition/><ColumnDefinition Width="Auto"/></Grid.ColumnDefinitions>
        <Image Source="{StaticResource Logo}" Width="44" Height="44"/>
        <StackPanel Grid.Column="1" Margin="14,0" VerticalAlignment="Center">
          <TextBlock Text="Claude Switch" FontSize="19" FontWeight="Bold"/>
          <TextBlock x:Name="Subtitulo" Foreground="{DynamicResource Suave}" TextWrapping="Wrap"/>
        </StackPanel>
        <Button x:Name="Fechar" Grid.Column="2" Background="Transparent" Padding="8,4" VerticalAlignment="Top" Content="&#10005;"/>
      </Grid>
      CONTEUDO
    </StackPanel>
  </Border>
</Window>
'@
        $nova = [Windows.Markup.XamlReader]::Parse($xaml.Replace('CONTEUDO', $Conteudo))

        # As mesmas cores do painel do app, no tema do Windows.
        $claro = (Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize' -Name AppsUseLightTheme -ErrorAction SilentlyContinue).AppsUseLightTheme
        $cores = if ($claro -eq 0) {
            @{ Fundo = '#242322'; Cartao = '#302E2C'; Realce = '#3D3A37'; Texto = '#F3F1EE'; Suave = '#B5B0A9'; Trilha = '#4B4845'; Borda = '#5A5652' }
        } else {
            @{ Fundo = '#F6F4F1'; Cartao = '#FFFFFF'; Realce = '#ECE8E3'; Texto = '#262321'; Suave = '#645E57'; Trilha = '#DDD8D2'; Borda = '#C9C3BC' }
        }
        foreach ($nome in $cores.Keys) { $nova.Resources[$nome] = [Windows.Media.BrushConverter]::new().ConvertFromString($cores[$nome]) }

        $nova.Icon = $nova.Resources['Logo']
        $nova.FindName('Topo').Add_MouseLeftButtonDown({ $janela.DragMove() })
        $nova.FindName('Fechar').Add_Click({ $janela.Close() })
        # Fechar no meio deixaria o trabalho pela metade.
        $nova.Add_Closing({ if ($tela.Trabalhando) { $_.Cancel = $true } })
        $nova.Add_Loaded({ [void]$janela.Activate() })
        $nova
    }

    function Mostra([string]$Pagina) {
        foreach ($nome in 'Inicio', 'Andamento', 'Final') {
            $janela.FindName($nome).Visibility = if ($nome -eq $Pagina) { 'Visible' } else { 'Collapsed' }
        }
        $janela.FindName('Fechar').Visibility = if ($Pagina -eq 'Andamento') { 'Hidden' } else { 'Visible' }
    }

    # O trabalho roda fora da janela, para ela nao travar; ela acompanha pelo $estado.
    function Comeca {
        $estado.Passo = 0; $estado.Porcento = -1; $estado.Detalhe = ''; $estado.Erro = $null; $estado.Fim = $false
        $tela.Trabalhando = $true
        Mostra 'Andamento'
        $tela.Tarefa = [powershell]::Create()
        [void]$tela.Tarefa.AddScript($trabalho.ToString()).AddArgument($estado).AddArgument($opcoes)
        [void]$tela.Tarefa.BeginInvoke()
        $relogio.Start()
    }

    function Move-Barra {
        $largura = $janela.FindName('Trilha').ActualWidth
        $barra = $janela.FindName('Barra')
        if ($estado.Porcento -ge 0) {
            $barra.Width = $largura * $estado.Porcento / 100
            $barra.Margin = '0'
        } else {
            $tela.Volta = ($tela.Volta + 5) % ($largura + 100)
            $barra.Width = 100
            $barra.Margin = [Windows.Thickness]::new($tela.Volta - 100, 0, 0, 0)
        }
        $janela.FindName('Detalhe').Text = $estado.Detalhe
    }

    $janela = Nova-Janela @'
      <StackPanel x:Name="Inicio">
        <Border Background="{DynamicResource Realce}" CornerRadius="10" Padding="16,12">
          <StackPanel>
            <Grid>
              <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width="Auto"/></Grid.ColumnDefinitions>
              <TextBlock x:Name="RotuloIdioma" VerticalAlignment="Center"/>
              <Border Grid.Column="1" Background="{DynamicResource Trilha}" CornerRadius="8" Padding="2">
                <StackPanel Orientation="Horizontal">
                  <RadioButton x:Name="Portugues" Content="Portugu&#234;s"/>
                  <RadioButton x:Name="Ingles" Content="English"/>
                </StackPanel>
              </Border>
            </Grid>
            <Border Height="1" Background="{DynamicResource Trilha}" Margin="0,12"/>
            <CheckBox x:Name="Iniciar"/>
          </StackPanel>
        </Border>
        <Button x:Name="Instalar" Style="{StaticResource Principal}" Margin="0,18,0,0" IsDefault="True"/>
      </StackPanel>
      <StackPanel x:Name="Andamento" Visibility="Collapsed">
        <StackPanel Orientation="Horizontal" Margin="0,4"><TextBlock x:Name="Sinal0" Width="26"/><TextBlock x:Name="Passo0"/></StackPanel>
        <StackPanel Orientation="Horizontal" Margin="0,4"><TextBlock x:Name="Sinal1" Width="26"/><TextBlock x:Name="Passo1"/></StackPanel>
        <StackPanel Orientation="Horizontal" Margin="0,4"><TextBlock x:Name="Sinal2" Width="26"/><TextBlock x:Name="Passo2"/></StackPanel>
        <Border x:Name="Trilha" Height="6" CornerRadius="3" Background="{DynamicResource Trilha}" ClipToBounds="True" Margin="0,16,0,8">
          <Border x:Name="Barra" CornerRadius="3" Background="#D97757" HorizontalAlignment="Left" Width="0"/>
        </Border>
        <TextBlock x:Name="Detalhe" FontSize="12" Foreground="{DynamicResource Suave}" TextTrimming="CharacterEllipsis"/>
      </StackPanel>
      <StackPanel x:Name="Final" Visibility="Collapsed">
        <TextBlock x:Name="Resultado" FontSize="17" FontWeight="SemiBold" TextWrapping="Wrap"/>
        <TextBlock x:Name="Mensagem" Foreground="{DynamicResource Suave}" TextWrapping="Wrap" Margin="0,6,0,18"/>
        <Button x:Name="Acao" Style="{StaticResource Principal}"/>
      </StackPanel>
'@

    function Escreve-Textos {
        $janela.FindName('Subtitulo').Text = T Subtitulo
        $janela.FindName('RotuloIdioma').Text = T Idioma
        $janela.FindName('Iniciar').Content = T Iniciar
        $janela.FindName('Instalar').Content = T Instalar
        $janela.FindName('Passo0').Text = T Uv
        $janela.FindName('Passo1').Text = T Cswap
        $janela.FindName('Passo2').Text = T App
    }
    function Mostra-Passos {
        foreach ($i in 0..2) {
            $sinal = $janela.FindName("Sinal$i")
            $feito = $i -lt $estado.Passo
            $agora = $i -eq $estado.Passo
            $sinal.Text = if ($feito) { [string][char]0x2713 } elseif ($agora) { [string][char]0x25CF } else { [string][char]0x25CB }
            $sinal.SetResourceReference([Windows.Controls.TextBlock]::ForegroundProperty, $(if ($feito) { 'Texto' } else { 'Suave' }))
            if ($agora) { $sinal.Foreground = [Windows.Media.BrushConverter]::new().ConvertFromString('#D97757') }
            $janela.FindName("Passo$i").SetResourceReference([Windows.Controls.TextBlock]::ForegroundProperty, $(if ($feito -or $agora) { 'Texto' } else { 'Suave' }))
        }
    }
    function Mostra-Final {
        if ($estado.Erro) {
            $janela.FindName('Resultado').Text = T Falhou
            $janela.FindName('Mensagem').Text = "$(T Conselho)`n`n$($estado.Erro)"
            $janela.FindName('Acao').Content = T DeNovo
        } else {
            $texto = T Bandeja
            $claude = (Get-Command claude -ErrorAction SilentlyContinue) -or (Test-Path "$env:USERPROFILE\.local\bin\claude.exe")
            if (-not $claude) { $texto += "`n`n$(T SemClaude)" }
            $janela.FindName('Resultado').Text = T Pronto
            $janela.FindName('Mensagem').Text = $texto
            $janela.FindName('Acao').Content = T Abrir
        }
        Mostra 'Final'
    }

    $relogio = New-Object Windows.Threading.DispatcherTimer
    $relogio.Interval = [TimeSpan]::FromMilliseconds(30)
    $relogio.Add_Tick({
        Mostra-Passos
        Move-Barra
        if ($estado.Fim) {
            $relogio.Stop()
            $tela.Tarefa.Dispose()
            $tela.Trabalhando = $false
            Mostra-Final
        }
    })
    $janela.FindName('Portugues').Add_Checked({ $tela.Idioma = 'pt'; Escreve-Textos })
    $janela.FindName('Ingles').Add_Checked({ $tela.Idioma = 'en'; Escreve-Textos })
    $janela.FindName('Instalar').Add_Click({
        $opcoes.Iniciar = [bool]$janela.FindName('Iniciar').IsChecked
        Guarda-Idioma
        Comeca
    })
    $janela.FindName('Acao').Add_Click({
        if ($estado.Erro) { Comeca; return }
        Start-Process (Join-Path $opcoes.Pasta 'ClaudeSwitch.exe') '--abrir'
        $janela.Close()
    })
    $janela.FindName('Iniciar').IsChecked = $inicia
    $janela.FindName($(if ($tela.Idioma -eq 'pt') { 'Portugues' } else { 'Ingles' })).IsChecked = $true
    [void]$janela.ShowDialog()
}

Install-ClaudeSwitch $Silencioso $Idioma $Iniciar
