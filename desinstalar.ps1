# Desinstala o Claude Switch em uma janela. As contas salvas so sao apagadas se voce pedir.
# Uninstalls Claude Switch in a window. The saved accounts are only deleted if you ask.
#
# Para desinstalar sem janela / without a window:
#   .\desinstalar.ps1 -Silencioso [-ApagarContas]
param([switch]$Silencioso, [switch]$ApagarContas)

function Uninstall-ClaudeSwitch([bool]$SemJanela, [bool]$Apaga) {
    $ErrorActionPreference = 'Stop'

    $textos = @{
        pt = @{
            Subtitulo = 'Desinstala&ccedil;&atilde;o'
            Explica = 'O app, os apelidos e as op&ccedil;&otilde;es ser&atilde;o removidos deste computador. O login atual do Claude Code n&atilde;o muda.'
            Apagar = 'Apagar tamb&eacute;m as contas salvas e o cswap'
            Aviso = 'Apaga tamb&eacute;m as janelas separadas do Claude Desktop, com o login e a lista de conversas de cada uma, e as conversas que s&oacute; o cswap guardou. Deixe desligado se pretende usar o app de novo.'
            Cancelar = 'Cancelar'
            Desinstalar = 'Desinstalar'
            Removendo = 'Removendo o Claude Switch&hellip;'
            Pronto = 'Claude Switch removido'
            Mantidas = 'As contas salvas e o cswap continuam neste computador.'
            Apagadas = 'As contas salvas e o cswap tamb&eacute;m foram apagados.'
            Fechar = 'Fechar'
            Falhou = 'N&atilde;o foi poss&iacute;vel desinstalar'
            Conselho = 'Se houver janelas do Claude abertas, feche-as e tente de novo.'
            DeNovo = 'Tentar de novo'
        }
        en = @{
            Subtitulo = 'Uninstall'
            Explica = 'The app, the account names and the options will be removed from this computer. Your current Claude Code login does not change.'
            Apagar = 'Also delete the saved accounts and cswap'
            Aviso = 'This also deletes the separate Claude Desktop windows, with the login and conversation list of each one, and any conversations only cswap has kept. Leave it off if you plan to use the app again.'
            Cancelar = 'Cancel'
            Desinstalar = 'Uninstall'
            Removendo = 'Removing Claude Switch&hellip;'
            Pronto = 'Claude Switch removed'
            Mantidas = 'The saved accounts and cswap are still on this computer.'
            Apagadas = 'The saved accounts and cswap were also deleted.'
            Fechar = 'Close'
            Falhou = 'Could not uninstall'
            Conselho = 'If any Claude windows are open, close them and try again.'
            DeNovo = 'Try again'
        }
    }

    $salvo = (Get-ItemProperty 'HKCU:\Software\ClaudeSwitch' -Name Language -ErrorAction SilentlyContinue).Language
    $idioma = if ($salvo -in 'pt', 'en') { $salvo } elseif ((Get-UICulture).TwoLetterISOLanguageName -eq 'pt') { 'pt' } else { 'en' }
    $tela = @{ Idioma = $idioma; Trabalhando = $false; Volta = 0; Tarefa = $null }
    $estado = [hashtable]::Synchronized(@{ Passo = 0; Porcento = -1; Detalhe = ''; Erro = $null; Fim = $false })
    $opcoes = @{ Pasta = "$env:LOCALAPPDATA\Programs\ClaudeSwitch"; Apagar = $Apaga }

    $trabalho = {
        param($estado, $opcoes)
        $ErrorActionPreference = 'Stop'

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

        try {
            Fecha-App
            # As contas vem primeiro: se o cswap se recusar, o app continua instalado para tentar de novo.
            if ($opcoes.Apagar) {
                $cswap = Acha 'cswap.exe'
                if ($cswap) {
                    # O cswap so apaga depois de um "y".
                    Executa "$env:SystemRoot\System32\cmd.exe" '/d', '/c', "echo y| `"$cswap`" purge"
                    Executa (Acha 'uv.exe') 'tool', 'uninstall', 'claude-swap'
                } elseif (Test-Path "$env:USERPROFILE\.claude-swap-backup") {
                    throw "cswap not found / nao encontrado: $env:USERPROFILE\.claude-swap-backup"
                }
            }
            Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' ClaudeSwitch -ErrorAction SilentlyContinue
            $restos = @(
                "$([Environment]::GetFolderPath('Programs'))\Claude Switch.lnk"
                $opcoes.Pasta
                'HKCU:\Software\ClaudeSwitch'
                'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\ClaudeSwitch'
            )
            foreach ($resto in $restos) { if (Test-Path $resto) { Remove-Item $resto -Recurse -Force } }
        } catch {
            $estado.Erro = "$($_.Exception.Message)"
        } finally {
            $estado.Fim = $true
        }
    }

    if ($SemJanela) {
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
        <TextBlock x:Name="Explica" TextWrapping="Wrap" Margin="0,0,0,14"/>
        <Border Background="{DynamicResource Realce}" CornerRadius="10" Padding="16,12">
          <StackPanel>
            <CheckBox x:Name="Apagar"/>
            <TextBlock x:Name="Aviso" FontSize="12" Foreground="{DynamicResource Suave}" TextWrapping="Wrap" Margin="0,4,52,0"/>
          </StackPanel>
        </Border>
        <Grid Margin="0,18,0,0">
          <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width="10"/><ColumnDefinition/></Grid.ColumnDefinitions>
          <Button x:Name="Cancelar" IsCancel="True"/>
          <Button x:Name="Desinstalar" Grid.Column="2" Style="{StaticResource Principal}"/>
        </Grid>
      </StackPanel>
      <StackPanel x:Name="Andamento" Visibility="Collapsed">
        <TextBlock x:Name="Removendo"/>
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
    $janela.FindName('Subtitulo').Text = T Subtitulo
    foreach ($nome in 'Explica', 'Aviso', 'Removendo') { $janela.FindName($nome).Text = T $nome }
    foreach ($nome in 'Cancelar', 'Desinstalar') { $janela.FindName($nome).Content = T $nome }
    $rotulo = New-Object Windows.Controls.TextBlock -Property @{ Text = (T Apagar); TextWrapping = 'Wrap' }
    $janela.FindName('Apagar').Content = $rotulo
    [Windows.Automation.AutomationProperties]::SetName($janela.FindName('Apagar'), (T Apagar))

    $relogio = New-Object Windows.Threading.DispatcherTimer
    $relogio.Interval = [TimeSpan]::FromMilliseconds(30)
    $relogio.Add_Tick({
        Move-Barra
        if ($estado.Fim) {
            $relogio.Stop()
            $tela.Tarefa.Dispose()
            $tela.Trabalhando = $false
            if ($estado.Erro) {
                $janela.FindName('Resultado').Text = T Falhou
                $janela.FindName('Mensagem').Text = "$(T Conselho)`n`n$($estado.Erro)"
                $janela.FindName('Acao').Content = T DeNovo
            } else {
                $janela.FindName('Resultado').Text = T Pronto
                $janela.FindName('Mensagem').Text = $(if ($opcoes.Apagar) { T Apagadas } else { T Mantidas })
                $janela.FindName('Acao').Content = T Fechar
            }
            Mostra 'Final'
        }
    })
    $janela.FindName('Desinstalar').Add_Click({
        $opcoes.Apagar = [bool]$janela.FindName('Apagar').IsChecked
        Comeca
    })
    $janela.FindName('Acao').Add_Click({ if ($estado.Erro) { Comeca } else { $janela.Close() } })
    $janela.FindName('Apagar').IsChecked = $Apaga
    [void]$janela.ShowDialog()
}

Uninstall-ClaudeSwitch $Silencioso $ApagarContas
