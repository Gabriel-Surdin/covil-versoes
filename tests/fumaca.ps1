# Teste de verdade no Windows do GitHub: instala, abre, mexe na janela, atualiza para uma versão boa,
# depois para uma quebrada (tem que voltar sozinha) e desinstala. Falha = o build falha.
# Uso: tests/fumaca.ps1 -Instalador a.exe -Boa b.exe -Quebrada c.exe -Fotos pasta
param([string]$Instalador, [string]$Boa, [string]$Quebrada, [string]$Fotos)
$ErrorActionPreference = 'Stop'
$prog = "$env:LOCALAPPDATA\Programs\Covil"; $dados = "$env:LOCALAPPDATA\Covil"; $log = "$dados\log.txt"; $exe = "$prog\Covil.exe"
New-Item -ItemType Directory -Force $Fotos | Out-Null
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @'
using System; using System.Text; using System.Runtime.InteropServices;
public static class J {
  public struct R { public int E, T, D, B; }
  public delegate bool Cada(IntPtr h, IntPtr p);
  [DllImport("user32.dll")] static extern bool EnumWindows(Cada c, IntPtr p);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r);
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out R r);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, int x, int y, int d, int e);
  [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
  public static IntPtr Achar(uint pid) { IntPtr a = IntPtr.Zero; EnumWindows((h, p) => { uint q; GetWindowThreadProcessId(h, out q); var s = new StringBuilder(99); GetWindowText(h, s, 99); if (q == pid && s.ToString() == "Covil") { a = h; return false; } return true; }, IntPtr.Zero); return a; }
}
'@
# O ícone como a Ilhota e o menu Iniciar pedem ao Windows; conta os pontos roxos do coiote antigo
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Icone {
  [StructLayout(LayoutKind.Sequential)] public struct S { public int x, y; }
  [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface F { [PreserveSig] int GetImage(S t, int o, out IntPtr h); }
  [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateItemFromParsingName(string c, IntPtr b, ref Guid i, [MarshalAs(UnmanagedType.Interface)] out F f);
  public static IntPtr Pegar(string c) { var i = typeof(F).GUID; F f; SHCreateItemFromParsingName(c, IntPtr.Zero, ref i, out f); IntPtr h; f.GetImage(new S { x = 48, y = 48 }, 1, out h); return h; }
}
'@
function Roxo($nome) {
  $b = [Drawing.Image]::FromHbitmap([Icone]::Pegar('shell:AppsFolder\GabrielSurdin.Covil')); $b.Save("$Fotos\$nome.png"); $n = 0
  foreach ($x in 0..($b.Width - 1)) { foreach ($y in 0..($b.Height - 1)) { $p = $b.GetPixel($x, $y); if ($p.B -gt $p.G + 40) { $n++ } } }
  $b.Dispose(); $n
}
function Diz($t) { Write-Host "[teste] $t" }
function Exige($ok, $t) { if ($ok) { Diz "ok: $t" } else { throw "FALHOU: $t" } }
function Linhas { if (Test-Path $log) { @(Get-Content $log -Encoding UTF8) } else { @() } }
function Espera($texto, $depois, $seg) { $f = (Get-Date).AddSeconds($seg); while ((Get-Date) -lt $f) { if (@(Linhas | Select-Object -Skip $depois | Where-Object { $_ -like "*$texto*" }).Count) { return $true }; Start-Sleep -Milliseconds 500 }; return $false }
function Foto($n) { $t = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $b = New-Object Drawing.Bitmap $t.Width, $t.Height; $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen(0, 0, 0, 0, $b.Size); $b.Save("$Fotos\$n.png"); $g.Dispose(); $b.Dispose() }
# Start-Process -Wait espera também os filhos (o Covil que o instalador abre); aqui só o próprio programa
function Roda($arq, $args2) { $p = Start-Process $arq $args2 -PassThru; [void]$p.Handle; if (-not $p.WaitForExit(180000)) { throw "FALHOU: $arq não terminou" } }
function Janela { $p = Get-Process Covil -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | Select-Object -First 1; if ($p) { [J]::Achar([uint32]$p.Id) } else { [IntPtr]::Zero } }
function Preparar($arquivo, $versao) {
  New-Item -ItemType Directory -Force "$dados\atualizacao" | Out-Null
  Copy-Item $arquivo "$dados\atualizacao\Covil-$versao.exe" -Force
  $h = (Get-FileHash "$dados\atualizacao\Covil-$versao.exe" -Algorithm SHA256).Hash.ToLower()
  [IO.File]::WriteAllText("$dados\atualizacao\pendente.json", (@{ Versao = $versao; Arquivo = "$dados\atualizacao\Covil-$versao.exe"; Sha256 = $h; Tentativas = 0 } | ConvertTo-Json))
}
try {
  try { Set-DisplayResolution -Width 1920 -Height 1080 -Force } catch { Diz "resolução: $_" }
  if (-not (Get-ItemProperty 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}' -ErrorAction SilentlyContinue)) {
    Diz 'instalando o WebView2'; Invoke-WebRequest 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' -OutFile "$env:TEMP\wv2.exe"; Start-Process "$env:TEMP\wv2.exe" '/silent /install' -Wait
  }
  Diz '0. ícone depois de atualizar das versões antigas'
  foreach ($v in '0.1.2', '0.2.0') {
    Invoke-WebRequest "https://github.com/Gabriel-Surdin/covil-versoes/releases/download/v$v/Covil-Instalador.exe" -OutFile "$env:TEMP\covil-$v.exe"
    Roda "$env:TEMP\covil-$v.exe" '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-'; Start-Sleep 4
    Diz "ícone com a ${v}: roxo=$(Roxo "0-icone-$v")"
  }
  Roda $Instalador '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-'; Start-Sleep 4
  $roxo = Roxo '0-icone-novo'
  Exige ($roxo -eq 0) "o ícone antigo sumiu (roxo=$roxo)"
  Roda $exe '--fechar'; Remove-Item $dados -Recurse -Force -ErrorAction SilentlyContinue

  Diz '1. instalar e abrir'
  Roda $Instalador '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-'
  Exige (Test-Path $exe) 'instalou'
  Exige (Espera 'página pronta' 0 60) 'a página abriu'
  Start-Sleep 3; Foto '1-aberto'
  $h = Janela; Exige ($h -ne [IntPtr]::Zero -and [J]::IsWindowVisible($h)) 'a janela está na tela'

  Diz '2. janela'
  $r = New-Object J+R; $c = New-Object J+R; $area = [Windows.Forms.Screen]::PrimaryScreen.WorkingArea
  Exige ([J]::IsZoomed($h)) 'abre maximizada'
  [void][J]::GetWindowRect($h, [ref]$r); [void][J]::GetClientRect($h, [ref]$c)
  Diz "maximizada $($r.E),$($r.T),$($r.D),$($r.B) cliente $($c.D)x$($c.B) área $area"
  Exige ($c.D -eq $area.Width -and $c.B -eq $area.Height) 'maximizada ocupa só a área livre, sem faixa de título'
  $medidas = @()
  foreach ($i in 1..3) { [void][J]::ShowWindow($h, 9); Start-Sleep 1; [void][J]::GetWindowRect($h, [ref]$r); $medidas += "$($r.E),$($r.T),$($r.D),$($r.B)"; if ($i -eq 1) { Start-Sleep 1; Foto '2-menor' }; [void][J]::ShowWindow($h, 3); Start-Sleep 1 }
  Diz ($medidas -join ' | '); Exige (@($medidas | Select-Object -Unique).Count -eq 1) 'o tamanho não muda ao maximizar e voltar'
  function Duplo($x, $y) { [void][J]::SetCursorPos($x, $y); Start-Sleep -Milliseconds 200; foreach ($i in 1..2) { [J]::mouse_event(2, 0, 0, 0, 0); [J]::mouse_event(4, 0, 0, 0, 0); Start-Sleep -Milliseconds 60 }; Start-Sleep 2 }
  function Puxa($x, $y, $x2, $y2) { [void][J]::SetCursorPos($x, $y); Start-Sleep -Milliseconds 300; [J]::mouse_event(2, 0, 0, 0, 0); foreach ($i in 1..20) { [void][J]::SetCursorPos($x + ($x2 - $x) * $i / 20, $y + ($y2 - $y) * $i / 20); Start-Sleep -Milliseconds 60 }; Start-Sleep -Milliseconds 400; [J]::mouse_event(4, 0, 0, 0, 0); Start-Sleep 2; [void][J]::GetWindowRect($h, [ref]$r); Diz "janela em $($r.E),$($r.T),$($r.D),$($r.B)" }
  Duplo 900 ($area.Y + 8); Exige (-not [J]::IsZoomed($h)) 'dois cliques no topo diminuem a janela'
  [void][J]::GetWindowRect($h, [ref]$r); Duplo ($r.E + 700) ($r.T + 12); Exige ([J]::IsZoomed($h)) 'e dois cliques aumentam de novo'
  Puxa 900 ($area.Y + 8) 800 300; Exige (-not [J]::IsZoomed($h) -and $r.T -gt 230 -and $r.T -le 300 -and $r.E -lt 800 -and $r.D -gt 800) 'maximizada, segurar o topo e puxar solta a janela embaixo do mouse'
  $antes = $r.T; $antesE = $r.E; Puxa 800 300 700 200; Exige ([math]::Abs($r.T - $antes + 100) -lt 12 -and [math]::Abs($r.E - $antesE + 100) -lt 12) 'em tamanho normal, o topo move a janela'
  Foto '2-movida'; Puxa 700 200 700 ($area.Y); Exige ([J]::IsZoomed($h)) 'levar até em cima maximiza'
  [void][J]::SendMessage($h, 0x10, [IntPtr]::Zero, [IntPtr]::Zero); Start-Sleep 2
  Exige (-not [J]::IsWindowVisible($h) -and (Get-Process Covil)) 'o X guarda perto do relógio'
  $t0 = Get-Date; Start-Process $exe; while (-not [J]::IsWindowVisible($h) -and ((Get-Date) - $t0).TotalSeconds -lt 25) { Start-Sleep -Milliseconds 200 }
  Get-Process Covil -ErrorAction SilentlyContinue | ForEach-Object { Diz "processo $($_.Id) respondendo=$($_.Responding) threads=$($_.Threads.Count) cpu=$($_.CPU)" }
  Diz "reabriu em $([int]((Get-Date) - $t0).TotalMilliseconds) ms"; Start-Sleep 1
  Exige ([J]::IsWindowVisible($h)) 'abrir de novo traz a mesma janela'
  Foto '3-reaberto'

  Diz '2b. Steam (uma pasta de mentira, com jogos de verdade)'
  function Tecla($t) { [Windows.Forms.SendKeys]::SendWait($t); Start-Sleep -Milliseconds 900 }
  function Tela($nome) { Clica 1500 20; Tecla '^k'; Tecla $nome; Tecla '{ENTER}'; Start-Sleep 1 } # pelo nome: a posição no menu muda
  function Clica($x, $y) { [J]::SetCursorPos($x, $y) | Out-Null; [J]::mouse_event(2, 0, 0, 0, 0); [J]::mouse_event(4, 0, 0, 0, 0); Start-Sleep -Milliseconds 900; [J]::SetCursorPos(1500, 900) | Out-Null; Start-Sleep -Milliseconds 700 }
  function Acf($id, $nome, $estado, $total, $baixado) { [IO.File]::WriteAllText("$st\steamapps\appmanifest_$id.acf", "`"AppState`"`n{`n`t`"appid`"`t`t`"$id`"`n`t`"name`"`t`t`"$nome`"`n`t`"StateFlags`"`t`t`"$estado`"`n`t`"installdir`"`t`t`"$nome`"`n`t`"SizeOnDisk`"`t`t`"12345678901`"`n`t`"BytesToDownload`"`t`t`"$total`"`n`t`"BytesDownloaded`"`t`t`"$baixado`"`n}`n") }
  Roda $exe '--fechar'
  $st = 'C:\SteamTeste'; $c = "$st\userdata\1\config"; New-Item -ItemType Directory -Force "$st\steamapps", "$st\config", $c | Out-Null
  New-Item 'HKCU:\Software\Valve\Steam' -Force | Out-Null; Set-ItemProperty 'HKCU:\Software\Valve\Steam' SteamPath 'c:/steamteste'
  [IO.File]::WriteAllText("$st\config\loginusers.vdf", "`"users`"`n{`n`"76561197960265729`"`n{`n`"PersonaName`" `"Teste \`"Aspas\`"`"`n`"MostRecent`" `"1`"`n}`n}")
  [IO.File]::WriteAllText("$st\steamapps\libraryfolders.vdf", "`"libraryfolders`"`n{`n`"0`"`n{`n`"path`" `"C:\\SteamTeste`"`n}`n`"1`"`n{`n`"path`" `"Z:\\NaoExiste`"`n}`n}")
  $t = [DateTimeOffset]::Now.ToUnixTimeSeconds()
  [IO.File]::WriteAllText("$c\localconfig.vdf", "`"UserLocalConfigStore`" { `"Software`" { `"Valve`" { `"Steam`" { `"apps`" {`n`"620`" { `"LastPlayed`" `"$t`" `"Playtime`" `"754`" }`n`"367500`" { `"LastPlayed`" `"$($t - 90000)`" `"Playtime`" `"2470`" }`n`"292030`" { `"LastPlayed`" `"$($t - 900000)`" `"Playtime`" `"6700`" }`n`"413150`" { `"LastPlayed`" `"$($t - 9900000)`" `"Playtime`" `"35`" }`n} } } } }")
  Acf 620 'Portal 2' 4 0 0; Acf 367500 'Dragons Dogma' 4 0 0; Acf 570 'Dota 2' 1049602 2000000000 500000000; Acf 228980 'Steamworks Common Redistributables' 4 0 0
  [IO.File]::WriteAllText("$dados\steam.json", "{`"donos`":[620,367500,570,292030],`"desejos`":[413150,1174180],`"quando`":`"$((Get-Date).ToString('s'))`",`"entrar`":false}")
  $n = (Linhas).Count; Start-Process $exe
  Exige (Espera 'biblioteca: 3 instalados, 4 jogados, 4 na conta, 4 na lista' $n 60) 'só mostra o que a conta tem: o jogo devolvido (413150) ficou de fora'
  $f = (Get-Date).AddSeconds(60); while ((Get-Date) -lt $f -and @(Get-ChildItem "$dados\imagens\steam" -Filter *-capa.jpg -ErrorAction SilentlyContinue).Count -lt 4) { Start-Sleep 1 }
  Exige ((Get-Content "$dados\catalogo.json" -Raw) -match 'Witcher') 'a loja deu o nome do jogo que não está instalado'
  $ims = @(Get-ChildItem "$dados\imagens\steam"); Diz "imagens: $($ims.Name -join ' ')"; Exige (@($ims | Where-Object Name -like '*-capa.jpg').Count -eq 4) 'baixou as quatro capas, sem a do jogo devolvido'
  Add-Type -AssemblyName System.Drawing; $cp = [Drawing.Image]::FromFile("$dados\imagens\steam\620-capa.jpg"); Exige ($cp.Width -le 400) "a capa fica no tamanho da tela ($($cp.Width) x $($cp.Height))"; $cp.Dispose()
  Start-Sleep 4; Foto '5-inicio'
  [void](Espera 'desejos da Steam: 2' $n 60); Tela 'Loja'; Start-Sleep 6; Foto '5b-loja-real'
  Tela 'Biblioteca'; Foto '6-biblioteca'; Acf 570 'Dota 2' 1049602 2000000000 1200000000; $agora = Get-Date; New-Item -ItemType Directory -Force "$st\logs" | Out-Null; [IO.File]::WriteAllText("$st\logs\content_log.txt", "[$($agora.AddSeconds(-40).ToString('yyyy-MM-dd HH:mm:ss'))] AppID 570 update started : download 1200000000/2000000000, store 0/0 `n[$($agora.AddSeconds(-20).ToString('yyyy-MM-dd HH:mm:ss'))] Current download rate: 40.000 Mbps`n"); Start-Sleep 6; Tela 'Downloads'; Foto '7-downloads'
  $n = (Linhas).Count; Acf 570 'Dota 2' 4 0 0; Exige (Espera 'pronto: Dota 2' $n 20) 'avisou que o download terminou'; Foto '8-pronto'
  Roda $exe '--fechar'; Remove-Item "$dados\steam.json"; $n = (Linhas).Count; Start-Process $exe
  Exige (Espera '0 na conta, 3 na lista' $n 60) 'sem conta conectada, mostra só os instalados'; Start-Sleep 5
  Clica 46 996; Clica 170 132; Foto '9-lojas'; Clica 1117 122; Start-Sleep 14; Foto '9-entrar'

  $PSNativeCommandArgumentPassing = 'Standard'
  Diz '2c. GOG (de mentira, com um joguinho que instala de verdade)'
  Roda $exe '--fechar'; $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = '--remote-debugging-port=9333'
  function Aperta($sel) { node "$PSScriptRoot\real.cjs" $Fotos clica $sel; if ($LASTEXITCODE -ne 0) { throw "FALHOU: apertar $sel" }; Start-Sleep 1 } # pelo nome: a posição muda com a tela
  $g = 'C:\GogTeste'; New-Item -ItemType Directory -Force $g | Out-Null
  [IO.File]::WriteAllText("$g\jogo.cs", 'class J { [System.STAThread] static void Main() { System.Windows.Forms.Application.Run(new System.Windows.Forms.Form { Text = "Jogo Falso", Width = 500, Height = 300 }); } }')
  & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe "/out:$g\jogo.exe" /r:System.Windows.Forms.dll "$g\jogo.cs"
  [IO.File]::WriteAllText("$g\jogo.iss", "[Setup]`nAppName=Jogo Falso`nAppVersion=1`nDefaultDirName={autopf}\Falso`nPrivilegesRequired=admin`nOutputDir=$g`nOutputBaseFilename=setup_falso`n[Files]`nSource: `"$g\jogo.exe`"; DestDir: `"{app}`"`n[Registry]`nRoot: HKLM32; Subkey: `"SOFTWARE\GOG.com\Games\1001`"; Flags: uninsdeletekey`nRoot: HKLM32; Subkey: `"SOFTWARE\GOG.com\Games\1001`"; ValueType: string; ValueName: `"gameName`"; ValueData: `"Jogo Falso`"`nRoot: HKLM32; Subkey: `"SOFTWARE\GOG.com\Games\1001`"; ValueType: string; ValueName: `"path`"; ValueData: `"{app}`"`nRoot: HKLM32; Subkey: `"SOFTWARE\GOG.com\Games\1001`"; ValueType: string; ValueName: `"exe`"; ValueData: `"{app}\jogo.exe`"`n")
  & "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" /Qp "$g\jogo.iss"; Exige ($LASTEXITCODE -eq 0) 'montou o joguinho'
  $srv = Start-Process node -ArgumentList "`"$PSScriptRoot\gog-falsa.cjs`"", "$g\setup_falso.exe" -PassThru -WindowStyle Hidden
  Diz "grátis de verdade: $((Get-Content "$dados\log.txt" -Encoding UTF8 | Select-String 'grátis' | Select-Object -Last 2) -join ' | ')"; Remove-Item "$dados\gratis.json" -ErrorAction SilentlyContinue
  Set-Content "$dados\dev.txt" '1'; [IO.File]::WriteAllText("$dados\lojas-teste.txt", 'http://127.0.0.1:8099')
  Add-Type -AssemblyName System.Windows.Forms
  function VaiAoJogo($q) { Clica 1500 20; Tecla '^k'; Tecla $q; Tecla '{ENTER}'; Start-Sleep 1 }
  # ferramentas, Ubisoft e EA de mentira
  & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo "/out:$g\ferramenta.exe" /r:System.Core.dll "$PSScriptRoot\ferramenta-falsa.cs"; Exige ($LASTEXITCODE -eq 0) 'montou as ferramentas de mentira'
  foreach ($x in 'legendary', 'nile') { New-Item -ItemType Directory -Force "$dados\ferramentas-teste\$x" | Out-Null; Copy-Item "$g\ferramenta.exe" "$dados\ferramentas-teste\$x\$x.exe" }
  node "$PSScriptRoot\ubisoft-falsa.cjs" "$env:LOCALAPPDATA\Ubisoft Game Launcher\cache\configuration\configurations"
  New-Item -ItemType Directory -Force 'C:\UbiTeste\Ubi Falso', 'C:\EaTeste\Corrida\__Installer' | Out-Null
  $ku = 'HKLM:\SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs\4'; New-Item $ku -Force | Out-Null; Set-ItemProperty $ku InstallDir 'C:/UbiTeste/Ubi Falso/'
  $ke = 'HKLM:\SOFTWARE\WOW6432Node\EA Games\Corrida'; New-Item $ke -Force | Out-Null; Set-ItemProperty $ke 'Install Dir' 'C:\EaTeste\Corrida\'; Set-ItemProperty $ke DisplayName "Corrida Falsa$([char]0x2122)"
  [IO.File]::WriteAllText('C:\EaTeste\Corrida\__Installer\installerdata.xml', '<DiPManifest><contentIDs><contentID>71715</contentID></contentIDs></DiPManifest>')
  $n = (Linhas).Count; Start-Process $exe; [void](Espera 'na lista' $n 60)
  Exige (Espera 'ubisoft: 2 jogos na biblioteca' $n 20) 'leu a biblioteca da Ubisoft, sem extra nem jogo da Steam'
  Exige (Espera 'lojas diretas: 3 jogos, 2 instalados' $n 20) 'achou o jogo da Ubisoft e o da EA instalados'
  Exige (Espera 'grátis: 3 ofertas' $n 30) 'juntou os jogos grátis, sem repetir e sem os de site desconhecido'; Start-Sleep 2; Tela 'gratis'; Start-Sleep 1; Foto '10-gratis'
  Aperta '[aria-label=Ajustes]'; Aperta '.sec >> text=Lojas'; Aperta '[aria-label="Conectar GOG"]'
  Exige (Espera 'gog: a conta tem 2 jogos' $n 60) 'conectou a GOG e leu a conta'; Start-Sleep 5; Foto '10-gog-conectada'
  Exige (-not (Select-String -Path "$dados\log.txt" -Pattern 'codigo-falso|acesso-falso|renova-falso' -Quiet)) 'o acesso não aparece no registro'
  Exige (-not ((Get-ChildItem $dados -File | Where-Object Extension -in '.json', '.acesso' | ForEach-Object { [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($_.FullName)) }) -match 'renova-falso')) 'o acesso fica guardado com proteção'
  VaiAoJogo 'Jogo Falso'; Foto '11-gog-jogo'; Aperta '.heroi .jogar'; Start-Sleep 2; Foto '12-gog-instalar'; Aperta '#ok'; Tela 'Downloads'; Start-Sleep 3; Foto '13-gog-baixando'
  Aperta '[data-jogo=pausar]'; Exige (Espera 'pausado: Jogo Falso' $n 10) 'pausou'; Start-Sleep 2; Foto '14-gog-pausado'
  $parte = (Get-ChildItem -Path C:\, D:\ -Directory -Filter Jogos -ErrorAction SilentlyContinue | Get-ChildItem -Recurse -File -Force -Filter *.parcial | Measure-Object Length -Sum).Sum; Diz "parado em $parte bytes"; Exige ($parte -gt 1MB) 'guardou o que já baixou'
  Aperta '[data-jogo=continuar]'; Exige (Espera 'pronto: Jogo Falso' $n 90) 'continuou, conferiu e instalou'; Exige (Espera 'gog: pacote em portugu' $n 5) 'o pacote em português da GOG veio junto'; Start-Sleep 2
  Exige ((Get-Content "$g\pedidos.txt") -match 'continua de [1-9]') 'continuou de onde parou, sem baixar de novo'
  VaiAoJogo 'Jogo Falso'; Foto '15-gog-pronto'; Aperta '.heroi .jogar'; Exige (Espera 'abriu: gog:1001' $n 30) 'abriu o jogo'; Exige ([bool](Get-Process jogo -ErrorAction SilentlyContinue)) 'o jogo está aberto'
  Start-Process $exe; Start-Sleep 4; Foto '16-gog-jogando'; Aperta '.heroi .jogar'; Exige (Espera 'fechou: gog:1001' $n 30) 'o botão Parar fechou o jogo'
  Aperta '.heroi [aria-label="Mais opções"]'; Tecla '{UP}'; Tecla '{ENTER}'; Foto '17-gog-tirar'; Tecla '{ENTER}'; Exige (Espera 'desinstalado: gog:1001' $n 60) 'desinstalou'
  Exige (-not (Test-Path 'HKLM:\SOFTWARE\WOW6432Node\GOG.com\Games\1001')) 'não sobrou nada do jogo'; Foto '18-gog-fim'

  Diz '2d. Epic e Prime (de mentira)'
  Aperta '[aria-label=Ajustes]'; Aperta '.sec >> text=Lojas'; Aperta '[aria-label="Conectar Epic"]'; Exige (Espera 'epic: a conta tem 2 jogos' $n 60) 'conectou a Epic; a expansão não virou jogo'; Start-Sleep 2
  Aperta '[aria-label="Conectar Prime"]'; Exige (Espera 'prime: a conta tem 1 jogos' $n 60) 'conectou o Prime'; Start-Sleep 2; Foto '20-lojas'
  Exige (-not (Select-String -Path "$dados\log.txt" -Pattern 'c0d1g0ep1c|codigo-amazon' -Quiet)) 'os códigos de acesso não aparecem no registro'
  Tela 'Biblioteca'; Start-Sleep 1; Foto '21-biblioteca'
  VaiAoJogo 'Epic Falso'; Aperta '.heroi .jogar'; Start-Sleep 3; Foto '22-epic-instalar'; Aperta '#ok'; Tela 'Downloads'; Start-Sleep 3; Foto '23-epic-baixando'
  Aperta '[data-jogo=pausar]'; Exige (Espera 'pausado: Epic Falso' $n 10) 'pausou a Epic'; Start-Sleep 2; Exige (-not (Get-Process legendary -ErrorAction SilentlyContinue)) 'pausar parou mesmo o download'
  Aperta '[data-jogo=continuar]'; Exige (Espera 'pronto: Epic Falso' $n 60) 'continuou e instalou pela Epic'; $pe = (Get-Content "$dados\epic\installed.json" -Raw | ConvertFrom-Json).Falso1.install_path; Exige ((Test-Path "$pe\vozes-pt.bin") -and (Espera 'epic: conferido Falso1, 2 arquivos' $n 5)) 'percebeu que o português não veio e completou'; Exige ((Get-Content "$g\completar.txt" -Raw).Trim() -eq 'aa:jogo.exe') 'só pediu o que faltava'; Exige ((Get-Content "$g\pedidos.txt") -match 'ferramenta continua de [1-9]') 'a Epic continuou de onde parou'; Start-Sleep 2
  VaiAoJogo 'Epic Falso'; Aperta '.heroi .jogar'; Exige (Espera 'abriu: epic:Falso1' $n 30) 'abriu o jogo da Epic'; Start-Process $exe; Start-Sleep 4; Aperta '.heroi .jogar'; Exige (Espera 'fechou: epic:Falso1' $n 30) 'fechou o jogo da Epic'
  $m = (Linhas).Count; Aperta '[aria-label=Ajustes]'; Aperta '.sec >> text=Lojas'; Aperta '[aria-label="Atualizar Epic"]'; Exige (Espera 'epic: 1 com vers' $m 30) 'viu que há versão nova'; Start-Sleep 2; Tela 'Downloads'; Start-Sleep 1; Foto '24-atualizando'
  Exige (Espera 'pronto: Epic Falso' $m 60) 'atualizou o jogo sozinho'; Exige ((Get-Content "$dados\epic\installed.json" -Raw) -match '"version":"2"') 'é a versão nova'; Start-Sleep 2
  $pe = (Get-Content "$dados\epic\installed.json" -Raw | ConvertFrom-Json).Falso1.install_path
  VaiAoJogo 'Epic Falso'; Aperta '.heroi [aria-label="Mais opções"]'; Tecla '{UP}'; Tecla '{ENTER}'; Tecla '{ENTER}'; Exige (Espera 'desinstalado: epic:Falso1' $n 60) 'desinstalou o da Epic'; Exige (-not (Test-Path $pe)) 'a pasta do jogo saiu'
  VaiAoJogo 'Prime Falso'; Aperta '.heroi .jogar'; Start-Sleep 3; Aperta '#ok'; Tela 'Downloads'; Start-Sleep 3
  $pp = (Get-Content "$dados\downloads.json" -Raw | ConvertFrom-Json)[0]; $pp = Join-Path $pp.Pasta 'Prime Falso'; Exige (Test-Path $pp) 'o Prime está baixando'
  Aperta '[data-jogo=cancelar]'; Foto '25-cancelar'; Tecla '{ENTER}'; Start-Sleep 3; Exige (-not (Test-Path $pp)) 'cancelar apagou só o que tinha baixado'; Exige (Test-Path (Split-Path $pp)) 'a pasta dos jogos continua lá'
  VaiAoJogo 'Prime Falso'; Aperta '.heroi .jogar'; Start-Sleep 3; Aperta '#ok'; Exige (Espera 'pronto: Prime Falso' $n 60) 'instalou pelo Prime'; Start-Sleep 2
  VaiAoJogo 'Prime Falso'; Aperta '.heroi .jogar'; Exige (Espera 'abriu: prime:' $n 30) 'abriu o jogo do Prime'; Start-Process $exe; Start-Sleep 4; Aperta '.heroi .jogar'; Exige (Espera 'fechou: prime:' $n 30) 'fechou o do Prime'
  Aperta '.heroi [aria-label="Mais opções"]'; Tecla '{UP}'; Tecla '{ENTER}'; Tecla '{ENTER}'; Exige (Espera 'desinstalado: prime:' $n 60) 'desinstalou o do Prime'; Foto '26-fim'

  Diz '2e. Loja, saves e ponte'
  Roda $exe '--fechar'; $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = '--remote-debugging-port=9333'
  & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo "/out:$g\cliente.exe" /r:System.Core.dll "$PSScriptRoot\..\docs\ponte\ClienteExemplo.cs"; Exige ($LASTEXITCODE -eq 0) 'o exemplo da ponte compila'
  $nv = 'C:\NuvemTeste\Covil Saves'; New-Item -ItemType Directory -Force $nv | Out-Null
  $sv = "$st\steamapps\common\Portal 2\portal2\SAVE"; New-Item -ItemType Directory -Force $sv | Out-Null; [IO.File]::WriteAllText("$sv\a.sav", 'um')
  New-Item -ItemType Directory -Force "$st\userdata\1\config\librarycache" | Out-Null; [IO.File]::WriteAllText("$st\userdata\1\config\librarycache\620.json", '[["badge",{"version":1,"data":{}}],["achievements",{"version":2,"data":{"nAchieved":1,"nTotal":51,"vecHighlight":[{"strID":"A","strName":"Primeiros passos","strDescription":"Comece","bAchieved":true,"rtUnlocked":1700000000,"strImage":"","flAchieved":80.1}],"vecUnachieved":[]}}]]')
  $cj = Get-Content "$dados\config.json" -Raw | ConvertFrom-Json; if (-not $cj.ajustes) { $cj | Add-Member -Force NoteProperty ajustes ([pscustomobject]@{}) }; $cj.ajustes | Add-Member -Force NoteProperty pasta_saves $nv; [IO.File]::WriteAllText("$dados\config.json", ($cj | ConvertTo-Json -Depth 9 -Compress))
  function Real($parte) { node "$PSScriptRoot\real.cjs" $Fotos $parte; if ($LASTEXITCODE -ne 0) { throw "FALHOU: $parte" } }
  function JogaPortal { Set-ItemProperty 'HKCU:\Software\Valve\Steam' RunningAppID 620 -Type DWord; Start-Sleep 4; Set-ItemProperty 'HKCU:\Software\Valve\Steam' RunningAppID 0 -Type DWord }
  $av = 'C:\AvulsoTeste\Meu Jogo v1.2'; New-Item -ItemType Directory -Force $av | Out-Null; Copy-Item "$g\jogo.exe" "$av\MeuJogo.exe"; Copy-Item "$g\jogo.exe" "$av\unins000.exe"; (Get-Item $av).LastWriteTime = (Get-Date).AddMinutes(-5)
  $cj.ajustes | Add-Member -Force NoteProperty pasta_avulsos 'C:\AvulsoTeste'; [IO.File]::WriteAllText("$dados\config.json", ($cj | ConvertTo-Json -Depth 9 -Compress))
  $cl = 'C:\ClassicosTeste\OneDrive\Classico'; New-Item -ItemType Directory -Force "$cl\Roms\nes", "$cl\Roms\PlayStation 2" | Out-Null # um jogo de NES feito aqui: só um laço sem fim
  $rom = New-Object byte[] (16 + 16384 + 8192); 0x4E, 0x45, 0x53, 0x1A, 1, 1 | ForEach-Object { $i = 0 } { $rom[$i++] = $_ }; $rom[16] = 0x4C; $rom[17] = 0; $rom[18] = 0x80; foreach ($v in 0x3FFA, 0x3FFC, 0x3FFE) { $rom[16 + $v] = 0; $rom[17 + $v] = 0x80 }
  [IO.File]::WriteAllBytes("$cl\Roms\nes\Jogo de Teste (USA).nes", $rom); [IO.File]::WriteAllText("$cl\Roms\PlayStation 2\Shadow of the Colossus (USA).iso", 'nada')
  $cj.ajustes | Add-Member -Force NoteProperty pasta_classicos $cl; [IO.File]::WriteAllText("$dados\config.json", ($cj | ConvertTo-Json -Depth 9 -Compress))
  $ajuda = (& "$g\cliente.exe") -join ''; Exige ($ajuda -eq 'instalado, protocolo 1') 'a Ilhota consegue saber que o Covil está instalado'
  $n = (Linhas).Count; [IO.File]::WriteAllText("$g\pede.cmd", '"C:\GogTeste\cliente.exe" "{\"v\":1,\"id\":1,\"tipo\":\"resumo\"}" > C:\GogTeste\r1.txt'); $pc = Start-Process "$g\pede.cmd" -PassThru -WindowStyle Hidden; Exige ($pc.WaitForExit(40000)) 'o pedido não fica preso'; $r1 = Get-Content "$g\r1.txt" -Raw -Encoding UTF8; Exige ($r1 -match '"ok":true' -and $r1 -match '"recentes"') 'a ponte abre o Covil quieto e responde'
  [void](Espera 'na lista' $n 60); Start-Sleep 8
  $r2 = & "$g\cliente.exe" '{"v":1,"id":7,"tipo":"buscar","q":"portal"}' '{"v":1,"id":8,"tipo":"jogar","jogo":"steam:999"}' '{"v":1,"id":9,"tipo":"inventado"}' 'isto nao e json' '{"v":1,"id":10,"tipo":"abrir","tela":"loja"}' '{"v":1,"id":11,"tipo":"arte","jogo":"steam:620"}' '{"v":1,"id":12,"tipo":"voltar"}'
  $b2 = $r2[0] | ConvertFrom-Json; Exige ($b2.id -eq 7 -and $b2.dados.jogos[0].id -eq 'steam:620' -and $b2.dados.jogos[0].instalado -and $b2.dados.jogos[0].capa -like 'data:image/jpeg*' -and $b2.dados.jogos[0].capa.Length -lt 56000) 'busca pela ponte, com capa pequena'
  Exige (($r2[1] | ConvertFrom-Json).erro -match 'encontrei' -and ($r2[2] | ConvertFrom-Json).erro -match 'desconhecido' -and ($r2[3] | ConvertFrom-Json).ok -eq $false -and ($r2[4] | ConvertFrom-Json).ok) 'pedido errado recebe um erro claro e não derruba a conversa'
  $ar = $r2[5] | ConvertFrom-Json; Exige ($ar.ok -and $ar.dados.jogo -eq 'steam:620' -and $ar.dados.arte -like 'data:image/jpeg*') "a arte larga vai pela ponte ($([int]($ar.dados.arte.Length / 1024)) KB)"; Exige (($r2[6] | ConvertFrom-Json).erro -match 'Nenhum jogo') 'voltar sem jogo aberto explica'
  # o lado da Ilhota de verdade: o mesmo arquivo que vai dentro dela
  dotnet publish "$PSScriptRoot\ponte\Ponte.csproj" -c Release -o "$g\ponte" | Out-Null; Exige ($LASTEXITCODE -eq 0) 'o lado da Ilhota compila'
  $il = (& "$g\ponte\PonteTeste.exe" 12 entrar arte:steam:620 buscar:portal voltar abrir:biblioteca) -join "`n"; Diz $il.Substring(0, [Math]::Min(1500, $il.Length))
  Exige ($il -match '"instalado":true,"nome":"Covil","ligado":true,"resumo":\{' -and $il -match 'jogosArte\(\{"jogo":"steam:620","arte":"data:image/jpeg;base64\(' -and $il -match 'jogosBusca\("portal",\{"jogos":\[\{"id":"steam:620"') 'a Ilhota recebe os jogos, a arte e a busca'
  Exige ($il -match 'jogosErro\(\{"pedido":"voltar".*Nenhum jogo' -and $il -match 'feito abrir') 'e explica o que não dá para fazer'
  Start-Sleep 3; $h = [J]::Achar((Get-Process Covil | Select-Object -First 1).Id); Exige ([J]::IsWindowVisible($h)) 'a ponte traz a janela do Covil'
  Exige (Espera 'loja: 8 jogos com pre' $n 30) 'baixou os preços da Loja'; Real 'loja'
  Exige (Espera 'avulso achado: Meu Jogo' 0 5) 'a pasta de avulsos entrou na biblioteca, com o nome limpo'; Real 'novo'
  VaiAoJogo 'Meu Jogo'; Aperta '.heroi .jogar'; Exige (Espera 'abriu: avulso:' $n 30) 'abriu o jogo avulso'; Exige ([bool](Get-Process MeuJogo -ErrorAction SilentlyContinue)) 'e é o programa certo, não o desinstalador'; Start-Process $exe; Start-Sleep 4; Aperta '.heroi .jogar'; Exige (Espera 'fechou: avulso:' $n 30) 'e fechou'
  $pt = "$st\steamapps\common\Portal 2"; Copy-Item "$g\jogo.exe" "$pt\portal2.exe" # o iniciador abre o jogo e fecha, como o SKSE; e anota o número que a Steam usa
  [IO.File]::WriteAllText("$g\skse.cs", 'class J { static void Main() { var a = System.AppDomain.CurrentDomain.BaseDirectory; System.IO.File.WriteAllText(a + "numero.txt", System.Environment.GetEnvironmentVariable("SteamAppId") ?? ""); System.Diagnostics.Process.Start(a + "portal2.exe"); } }')
  & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe "/out:$pt\skse64_loader.exe" "$g\skse.cs"; Exige ($LASTEXITCODE -eq 0) 'montou o iniciador de mentira'
  $m = (Linhas).Count; Real 'faz-parte'; Start-Sleep 2; [Windows.Forms.SendKeys]::SendWait("$pt\skse64_loader.exe"); Start-Sleep 1; Foto '37a-janela-do-windows'; [Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep 2; Real 'faz-parte-sim'; Exige (Espera 'abrir com: steam:620 usa skse64_loader.exe' $m 10) 'adicionar o iniciador de um jogo vira o Abrir com dele'
  VaiAoJogo 'Portal 2'; Aperta '.heroi .jogar'; Exige (Espera 'abriu com skse64_loader.exe: steam:620' $m 20) 'o Jogar abre pelo programa escolhido'; Start-Sleep 14; Exige ([bool](Get-Process portal2 -ErrorAction SilentlyContinue)) 'o jogo está aberto'; Exige ((Get-Content "$pt\numero.txt" -Raw) -eq '620') 'com o número da Steam'
  $rj = (& "$g\cliente.exe" '{"v":1,"id":1,"tipo":"resumo"}') | ConvertFrom-Json; Exige ($rj.dados.jogando.id -eq 'steam:620') 'o Covil sabe que é o Portal 2, mesmo sem a Steam dizer'; Start-Process $exe; Start-Sleep 4; Foto '37b-jogando-com'
  Aperta '.heroi .jogar'; $f = (Get-Date).AddSeconds(30); while ((Get-Process portal2 -ErrorAction SilentlyContinue) -and (Get-Date) -lt $f) { Start-Sleep 1 }; Exige (-not (Get-Process portal2 -ErrorAction SilentlyContinue)) 'o Parar fecha o jogo'; Start-Sleep 12; $rj = (& "$g\cliente.exe" '{"v":1,"id":1,"tipo":"resumo"}') | ConvertFrom-Json; Exige ($null -eq $rj.dados.jogando) 'e o Covil vê que fechou'
  Real 'abrir-com'; Remove-Item "$pt\skse64_loader.exe"; Real 'sem-abrir-com'; Exige (Espera 'abrir com: steam:620 usa o original' $m 10) 'sem o programa, volta ao original'; Remove-Item "$pt\portal2.exe", "$pt\numero.txt"
  $rs = @((Linhas)[$m..9999] -match 'abrir com|jogar com'); Diz ($rs -join ' | ')
  # o jogo fecha e a Steam continua dizendo que está aberto
  function Jogando($sim, $seg) { $f = (Get-Date).AddSeconds($seg); do { $q = (& "$g\cliente.exe" '{"v":1,"id":1,"tipo":"resumo"}') | ConvertFrom-Json; if (($q.dados.jogando.id -eq 'steam:620') -eq $sim) { return $true }; Start-Sleep 1 } while ((Get-Date) -lt $f); return $false }
  Copy-Item "$g\jogo.exe" "$pt\portal2.exe"; $pj = Start-Process "$pt\portal2.exe" -PassThru; Set-ItemProperty 'HKCU:\Software\Valve\Steam' RunningAppID 620 -Type DWord
  Exige (Jogando $true 30) 'o Covil vê o jogo da Steam aberto'; Start-Sleep 12; Exige (Jogando $true 1) 'e ele continua aberto'; $pj.Kill(); Exige (Jogando $false 60) 'o jogo fechou: o Parar some mesmo com a Steam dizendo que está aberto'
  $pj = Start-Process "$pt\portal2.exe" -PassThru; Exige (Jogando $true 40) 'abriu de novo: volta a mostrar'; $pj.Kill(); Exige (Jogando $false 60) 'e fecha de novo'
  Set-ItemProperty 'HKCU:\Software\Valve\Steam' RunningAppID 0 -Type DWord; Start-Sleep 12; Set-ItemProperty 'HKCU:\Software\Valve\Steam' RunningAppID 620 -Type DWord; Exige (Jogando $true 30) 'sem nunca ver o jogo na pasta, vale a palavra da Steam'
  & "$g\cliente.exe" '{"v":1,"id":1,"tipo":"parar","jogo":"steam:620"}' | Out-Null; Exige (Jogando $false 30) 'e o Parar resolve na hora'; Set-ItemProperty 'HKCU:\Software\Valve\Steam' RunningAppID 0 -Type DWord; Start-Sleep 12
  # jogo que ignora o pedido de fechar, com duas janelas: o Parar encerra mesmo assim. E o que fecha devagar tem tempo de gravar
  [IO.File]::WriteAllText("$g\surdo.cs", 'using System.Windows.Forms; class J { static Form F(string t) { var f = new Form { Text = t, Width = 400, Height = 200 }; f.FormClosing += (s, e) => e.Cancel = true; return f; } [System.STAThread] static void Main() { F("Jogo Surdo 2").Show(); Application.Run(F("Jogo Surdo")); } }')
  [IO.File]::WriteAllText("$g\lento.cs", 'using System.Windows.Forms; class J { [System.STAThread] static void Main() { Application.Run(new Form { Text = "Jogo Lento" }); System.Threading.Thread.Sleep(12000); System.IO.File.WriteAllText(@"C:\GogTeste\gravou.txt", "sim"); } }')
  foreach ($x in 'surdo', 'lento') { & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe "/out:$g\$x.exe" /r:System.Windows.Forms.dll "$g\$x.cs"; Exige ($LASTEXITCODE -eq 0) "montou o jogo $x" }
  function Sumiu($seg) { $f = (Get-Date).AddSeconds($seg); while ((Get-Process portal2 -ErrorAction SilentlyContinue) -and (Get-Date) -lt $f) { Start-Sleep 1 }; return -not (Get-Process portal2 -ErrorAction SilentlyContinue) }
  foreach ($x in 'surdo', 'lento') {
    Copy-Item "$g\$x.exe" "$pt\portal2.exe" -Force; Start-Process "$pt\portal2.exe"; Set-ItemProperty 'HKCU:\Software\Valve\Steam' RunningAppID 620 -Type DWord; Exige (Jogando $true 30) "o jogo $x abriu"; $m = (Linhas).Count
    if ($x -eq 'surdo') { Start-Process $exe; Start-Sleep 4; VaiAoJogo 'Portal 2'; Aperta '.heroi .jogar' } else { & "$g\cliente.exe" '{"v":1,"id":1,"tipo":"parar","jogo":"steam:620"}' | Out-Null }
    Exige (Sumiu 35) "o Parar fecha o jogo $x"; $como = if ($x -eq 'surdo') { 'encerrado' } else { 'fechou ao pedir' }; Exige (Espera "parar: steam:620, $como" $m 10) "jogo ${x}: $como"; Exige (Jogando $false 30) 'e volta o Jogar'
    Set-ItemProperty 'HKCU:\Software\Valve\Steam' RunningAppID 0 -Type DWord; Start-Sleep 12
  }
  Exige (Test-Path "$g\gravou.txt") 'o jogo lento terminou de gravar'; Remove-Item "$pt\portal2.exe"
  Exige (Espera 'clássicos: 2 jogos de 2 consoles' 0 20) 'leu os clássicos pelo nome da pasta'; Exige (Espera 'capas de clássicos: 1 de 2' 0 60) 'a capa de verdade veio do acervo aberto'
  Real 'classicos'; $m = (Linhas).Count; VaiAoJogo 'Jogo de Teste'; Aperta '.heroi .jogar'; Start-Sleep 12; Foto '38-baixando-emulador'; Exige (Espera 'abriu: classico:nes' $m 240) 'baixou o RetroArch de verdade e abriu o jogo'; Start-Sleep 6; Foto '39-classico-aberto'
  Real 'abre-painel'; Exige (Espera 'painel aberto' $m 10) 'o painel abre por cima do jogo'; Start-Sleep 5; Foto '42-painel'; Exige (@((Linhas) -match 'painel fechado').Count -eq 0) 'e continua aberto'
  node "$PSScriptRoot\real.cjs" $Fotos no-painel salvar; Exige ($LASTEXITCODE -eq 0) 'apertou Save rápido'; Start-Sleep 4; Foto '42b-voltou-ao-jogo'; Diz "estados: $((Get-ChildItem "$dados\classicos" -Recurse -File -Filter '*.state*' | ForEach-Object FullName) -join '; ')"; Exige (@(Get-ChildItem "$dados\classicos\estados\nes" -File -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '\.state' }).Count -ge 1) 'o RetroArch guardou o save rápido de verdade'
  Start-Process $exe; Start-Sleep 3; $v = (Linhas).Count; Real 'voltar-jogo'; Exige (Espera 'voltou ao jogo' $v 10) 'o painel do Covil devolve ao jogo aberto'; Exige (@(Linhas | Select-Object -Skip $v | Where-Object { $_ -match 'não achada' }).Count -eq 0) 'achando a janela dele'; Start-Sleep 2; Foto '42c-voltar-ao-jogo'
  $sl = "$dados\classicos\saves\nes"; [IO.File]::WriteAllText("$sl\Jogo de Teste (USA).srm", 'save um'); Start-Process $exe; Start-Sleep 4; Aperta '.heroi .jogar'; Exige (Espera 'fechou: classico:nes' $m 40) 'fechou o clássico'
  Exige (Espera 'save de clássico guardado' $m 20) 'o save subiu para a pasta da pessoa'; Exige ((Get-Content "$cl\Saves\nes\Jogo de Teste (USA).srm" -Raw) -eq 'save um') 'e é o save certo'
  Start-Sleep 2; [IO.File]::WriteAllText("$sl\Jogo de Teste (USA).srm", 'save dois'); Real 'save-classico'; Exige ((Get-Content "$cl\Saves\nes\Jogo de Teste (USA).srm" -Raw) -eq 'save um' -and (Get-Content "$sl\Jogo de Teste (USA).srm" -Raw) -eq 'save um') 'voltou o save antigo nos dois lugares'
  Exige (@(Get-ChildItem "$cl\Saves\nes\_versoes" -Recurse -Filter *.srm | Where-Object { (Get-Content $_.FullName -Raw) -eq 'save dois' }).Count -ge 1) 'e o mais novo ficou guardado'; Exige (@(Get-ChildItem "$cl\Saves\nes\_versoes" -Directory).Count -eq 2) 'sem cópia repetida'
  $m = (Linhas).Count; Real 'emuladores'; [void](Espera 'emuladores conferidos' $m 420); Linhas | Select-Object -Skip $m | Where-Object { $_ -match 'emulador' } | ForEach-Object { Diz $_ }; Exige (-not (Linhas | Select-Object -Skip $m | Where-Object { $_ -match 'emulador falhou' -and $_ -notmatch 'Dolphin' })) 'os emuladores baixam do endereço oficial' # o site do Dolphin às vezes recusa os computadores do GitHub
  Real 'tv'; Roda $exe '--tv'; Start-Sleep 3; Foto '43-tv-pelo-atalho'; Exige ((Linhas)[-1..-6] -match ' modo tv$') 'o atalho --tv abre direto no Modo TV'; Real 'sai-tv'; Start-Sleep 2
  # botão direito no ícone da barra de tarefas: a lista é do Windows, então abre com o mouse de verdade
  Exige ((Linhas) -match 'barra de tarefas: \d+ jogos e 9 opções') 'a lista da barra de tarefas foi escrita'; Exige (-not ((Linhas) -match 'barra de tarefas: [^\d]')) 'e o Windows aceitou'
  [J]::SetCursorPos(662, 1060) | Out-Null; Start-Sleep 1; [J]::mouse_event(8, 0, 0, 0, 0); [J]::mouse_event(16, 0, 0, 0, 0); Start-Sleep 3; Foto '44-barra-de-tarefas'; Tecla '{ESC}'; Start-Sleep 1
  Start-Process $exe '--ir downloads'; Exige (Espera 'pedido da barra: --ir downloads' 0 10) 'uma opção da lista chega ao Covil aberto'; Start-Sleep 2; Foto '44b-pedido'; $m = (Linhas).Count; Start-Process $exe '--jogar "avulso:nao-existe"'; Start-Sleep 2; Exige (@((Linhas)[$m..9999] -match 'abriu:').Count -eq 0) 'e um jogo que não existe não abre nada'
  Real 'bandeja'; Start-Sleep 2; Foto '37-bandeja'; Tecla '{DOWN}'; Start-Sleep 1; Foto '37b-bandeja'; Tecla '{ESC}'
  $o = Start-Process "$g\cliente.exe" 'ouvir 25' -PassThru -WindowStyle Hidden -RedirectStandardOutput "$g\eventos.txt"; Start-Sleep 2
  $pi = Start-Process "$g\ponte\PonteTeste.exe" '40' -RedirectStandardOutput "$g\ilhota.txt" -PassThru -WindowStyle Hidden
  JogaPortal; Exige (Espera 'save guardado: Portal 2' $n 30) 'guardou o save sozinho ao fechar o jogo'; $pi.WaitForExit(50000) | Out-Null; $it = Get-Content "$g\ilhota.txt" -Raw -Encoding UTF8; Exige ($it -match '"jogando":\{"id":"steam:620"' -and $it -match '"jogandoDesde":"20' -and $it.LastIndexOf('"jogando":null') -gt $it.LastIndexOf('"jogando":{')) 'a Ilhota vê o jogo abrir, há quanto tempo, e fechar'
  Start-Sleep 2; [IO.File]::WriteAllText("$sv\a.sav", 'dois!'); $m = (Linhas).Count; JogaPortal; Exige (Espera 'save guardado: Portal 2' $m 30) 'guardou a versão nova'
  $m = (Linhas).Count; JogaPortal; Start-Sleep 8; Exige (@(Get-ChildItem "$nv\Portal 2" -Filter *.zip).Count -eq 2) 'sem mudança, não guarda repetido'
  $o.WaitForExit(30000) | Out-Null; $ev = Get-Content "$g\eventos.txt" -Raw -Encoding UTF8; Exige ($ev -match '"evento":"jogo-abriu","dados":\{"id":"steam:620","nome":"Portal 2"' -and $ev -match 'jogo-fechou') 'a ponte avisa quando um jogo abre e fecha'
  Exige (($ev + ($r2 -join '')) -notmatch 'NuvemTeste|SAVE|acesso') 'nada de conta nem de caminho de save passa pela ponte'
  Real 'saves'; Exige ([IO.File]::ReadAllText("$sv\a.sav") -eq 'um') 'o save voltou de verdade'; Exige (@(Get-ChildItem "$nv\Portal 2" -Filter '*antes de voltar.zip').Count -eq 1) 'e o anterior ficou guardado'
  Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem; $fz = "$nv\Portal 2\2099-01-01 10.00.00 (INVASOR).zip"; $z = [IO.Compression.ZipFile]::Open($fz, 'Create')
  foreach ($x in @('s/0', 'mau'), @('covil.json', '{"v":1,"arquivos":{"s/0":"<home>/mau.txt"}}')) { $w = New-Object IO.StreamWriter $z.CreateEntry($x[0]).Open(); $w.Write($x[1]); $w.Dispose() }; $z.Dispose()
  Real 'mau'; Exige (-not (Test-Path "$env:USERPROFILE\mau.txt") -and [IO.File]::ReadAllText("$sv\a.sav") -eq 'um') 'o save adulterado não escreveu nada'
  $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = ''; Roda $exe '--fechar'
  $cj = Get-Content "$dados\config.json" -Raw | ConvertFrom-Json; $cj.ajustes.pasta_saves = ''; $cj.ajustes.pasta_avulsos = ''; $cj.ajustes.pasta_classicos = '-'; [IO.File]::WriteAllText("$dados\config.json", ($cj | ConvertTo-Json -Depth 9 -Compress)); Remove-Item 'C:\NuvemTeste' -Recurse; Start-Process $exe; Start-Sleep 5
  Remove-Item $ku, $ke -Recurse; Remove-Item 'C:\UbiTeste', 'C:\EaTeste', "$env:LOCALAPPDATA\Ubisoft Game Launcher" -Recurse
  Stop-Process $srv.Id -ErrorAction SilentlyContinue; Roda $exe '--fechar'; Remove-Item "$dados\dev.txt", "$dados\lojas-teste.txt"; Remove-Item "$dados\ferramentas-teste" -Recurse; Start-Process $exe; Start-Sleep 5
  $pp = (Get-Content "$dados\config.json" -Raw | ConvertFrom-Json).ajustes.pasta_avulsos_padrao; Exige ($pp -and (Test-Path $pp)) "a pasta padrão dos outros jogos existe: $pp"
  Diz "listas: $(Test-Path "$dados\listas.json")"

  Diz '3. atualizar para uma versão boa'
  Roda $exe '--fechar'; Preparar $Boa '9.9.8'; $n = (Linhas).Count
  Start-Process $exe
  Exige (Espera 'vigia: a versão 9.9.8 abriu bem' $n 120) 'atualizou e o vigia confirmou'
  Exige ((Get-Item $exe).VersionInfo.ProductVersion -like '9.9.8*') 'é a 9.9.8 que está instalada'

  Diz '4. atualizar para uma versão quebrada'
  Roda $exe '--fechar'; Preparar $Quebrada '9.9.9'; $n = (Linhas).Count
  Start-Process $exe
  Exige (Espera 'vigia: a versão 9.9.8 está de volta' $n 240) 'a anterior voltou sozinha'
  Exige (Espera 'página pronta' $n 60) 'e abriu'
  Exige ((Get-Item $exe).VersionInfo.ProductVersion -like '9.9.8*' -and (Test-Path "$prog\interface\app.js")) 'com os arquivos certos'
  Exige ((Get-Content "$dados\config.json" -Raw) -match '"atualizacao_ruim":"9.9.9"') 'a versão ruim ficou marcada'
  Start-Sleep 3; Foto '4-voltou'

  Diz '5. desinstalar'
  Roda "$prog\unins000.exe" '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART'; Start-Sleep 8
  Exige (-not (Test-Path $exe)) 'desinstalou'
  Exige (Test-Path "$dados\config.json") 'guardou os dados'
  Exige (-not (Test-Path "$dados\anterior")) 'apagou a cópia da versão anterior'
  Exige (-not (Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -ErrorAction SilentlyContinue).'Covil.Novo') 'não abre mais com o Windows'
}
catch { try { Foto 'erro' } catch { }; Write-Host "::error::$_"; exit 1 }
finally {
  # O espaço de arquivos do GitHub pode estar cheio: as fotos também saem no registro, pequenas
  Get-ChildItem $Fotos -Filter *.png | ForEach-Object {
    $i = [Drawing.Image]::FromFile($_.FullName); $b = New-Object Drawing.Bitmap $i, 1120, ([int](1120 * $i.Height / $i.Width)); $m = New-Object IO.MemoryStream; $b.Save($m, [Drawing.Imaging.ImageFormat]::Jpeg); $i.Dispose(); $b.Dispose()
    $t = [Convert]::ToBase64String($m.ToArray()); Write-Host "FOTO-INICIO $($_.BaseName)"; for ($k = 0; $k -lt $t.Length; $k += 4000) { Write-Host "FOTO=$($t.Substring($k, [Math]::Min(4000, $t.Length - $k)))" }
  }
  Write-Host '--- log do Covil ---'; Linhas | ForEach-Object { Write-Host $_ }; if (Test-Path $log) { Copy-Item $log $Fotos } }
