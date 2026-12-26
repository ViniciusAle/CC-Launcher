<#
Monta em dist\ a pasta pronta do launcher e o "Instalar Cobble Crashers.exe", que é o arquivo para os jogadores.
  -Pacote  o .mrpack com os mods (padrão: o mais novo em pacotes\)
  -Base    pasta do Prism Launcher 12 (padrão: base\prism e, se não existir, o Prism instalado neste computador)
#>
param([string]$Pacote, [string]$Base)
$ErrorActionPreference = 'Stop'
$r = $PSScriptRoot
$dist = "$r\dist\CobbleCrashers"
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$wpf = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF"

if (-not $Pacote) { $Pacote = Get-ChildItem "$r\pacotes\*.mrpack" | Sort-Object LastWriteTime | Select-Object -Last 1 -ExpandProperty FullName }
if (-not $Pacote -or -not (Test-Path $Pacote)) { throw 'Falta o pacote de mods (.mrpack) em pacotes\. Veja o README.' }
if (-not $Base) { $Base = "$r\base\prism"; if (-not (Test-Path $Base)) { $Base = "$env:LOCALAPPDATA\Programs\PrismLauncher" } }
if (-not (Test-Path "$Base\prismlauncher.exe")) { throw "Não achei o Prism Launcher em $Base" }

# Versão light: confere a lista antes de montar, para um erro de digitação não chegar aos jogadores.
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead($Pacote)
try {
    $leitor = New-Object IO.StreamReader ($zip.GetEntry('modrinth.index.json').Open()), ([Text.Encoding]::UTF8)
    $doPacote = @(($leitor.ReadToEnd() | ConvertFrom-Json).files.path) + @($zip.Entries.FullName | Where-Object { $_ -like 'overrides/*' } | ForEach-Object { $_.Substring(10) })
} finally { $zip.Dispose() }
$nomes = $doPacote | Where-Object { $_ -match '^(mods|resourcepacks)/[^/]+' } | ForEach-Object { $_.Split('/')[1] } | Sort-Object -Unique
$precisa = 'ccclient', 'cobblemon', 'mega_showdown', 'accessories', 'architectury', 'geckolib', 'kotlinforforge', 'owo-lib'
$fora = @(foreach ($l in [IO.File]::ReadAllLines("$r\light.txt")) {
    $l = $l.Trim(); if (-not $l -or $l.StartsWith('#')) { continue }
    $achou = @($nomes | Where-Object { $_.IndexOf($l, [StringComparison]::OrdinalIgnoreCase) -ge 0 })
    if (-not $achou) { throw "light.txt: nenhum arquivo do pacote tem '$l' no nome." }
    foreach ($a in $achou) { if ($a -like '*.jar' -and ($precisa | Where-Object { $a.StartsWith($_, [StringComparison]::OrdinalIgnoreCase) })) { throw "light.txt: '$l' desligaria $a, e o jogo precisa dele." } }
    $achou
}) | Sort-Object -Unique
Write-Host "Desligados na versão light: $($fora -join ', ')"

# A montagem nunca apaga uma pasta em que alguém já entrou com a conta.
if (Test-Path "$dist\prism\accounts.json") { throw "$dist já foi usada e tem uma conta dentro. Mova ou apague essa pasta antes de montar de novo." }
if (Test-Path $dist) { Remove-Item -Recurse -Force $dist }
New-Item -ItemType Directory -Force "$dist\arquivos\fontes", "$dist\prism\instances\cobblecrashers", "$dist\prism\icons", "$dist\prism\translations", "$r\build" | Out-Null

# Arte: fundo em JPG e ícone do programa
Add-Type -AssemblyName System.Drawing
$jpg = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
$q = New-Object Drawing.Imaging.EncoderParameters 1
$q.Param[0] = New-Object Drawing.Imaging.EncoderParameter ([Drawing.Imaging.Encoder]::Quality), 88L
$img = [Drawing.Image]::FromFile("$r\arte\fundo-original.png")
$img.Save("$dist\arquivos\fundo.jpg", $jpg, $q); $img.Dispose()

$logo = [Drawing.Image]::FromFile("$r\arte\logo-64.png")
$png = @(foreach ($t in 256, 64, 48, 32, 16) {
    $b = New-Object Drawing.Bitmap $t, $t
    $g = [Drawing.Graphics]::FromImage($b)
    $g.InterpolationMode = $(if ($t -ge 64) { 'NearestNeighbor' } else { 'HighQualityBicubic' }); $g.PixelOffsetMode = 'Half'
    $g.DrawImage($logo, 0, 0, $t, $t); $g.Dispose()
    $m = New-Object IO.MemoryStream; $b.Save($m, [Drawing.Imaging.ImageFormat]::Png); $b.Dispose()
    [pscustomobject]@{ T = $t; D = $m.ToArray() }
})
$logo.Dispose()
$w = New-Object IO.BinaryWriter ([IO.File]::Create("$r\build\icone.ico"))
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$png.Count); $pos = 6 + 16 * $png.Count
foreach ($p in $png) {
    $w.Write([byte]($p.T % 256)); $w.Write([byte]($p.T % 256)); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$p.D.Length); $w.Write([uint32]$pos); $pos += $p.D.Length
}
foreach ($p in $png) { $w.Write([byte[]]$p.D) }
$w.Close()

# Programa
& $csc /nologo /codepage:65001 /optimize /target:winexe /out:"$dist\Cobble Crashers.exe" /win32icon:"$r\build\icone.ico" `
    /resource:"$r\src\Janela.xaml,Janela.xaml" /resource:"$r\src\Estilos.xaml,Estilos.xaml" /lib:"$wpf" /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll `
    /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll `
    "$r\src\Launcher.cs" "$r\src\Pacote.cs" "$r\src\Instalacao.cs" "$r\src\Visual.cs"
if ($LASTEXITCODE) { throw 'O programa não compilou.' }

Copy-Item "$r\arte\logo-64.png" "$dist\arquivos\"
Copy-Item "$r\arte\fontes\*" "$dist\arquivos\fontes\"
Copy-Item $Pacote "$dist\arquivos\pacote.mrpack"
Copy-Item "$r\light.txt" "$dist\arquivos\"
Copy-Item "$r\LEIA-ME.txt" $dist

# Prism: só o programa. Contas, instâncias e ajustes deste computador ficam de fora.
$programa = '*.dll', 'prismlauncher*.exe', 'qt.conf', 'qtlogging.ini', 'iconengines', 'imageformats', 'jars', 'platforms', 'styles', 'tls', 'vc_redist'
foreach ($p in $programa) { Copy-Item -Recurse "$Base\$p" "$dist\prism\" -ErrorAction SilentlyContinue }
Set-Content -Encoding ascii "$dist\prism\portable.txt" ''
Copy-Item -Recurse "$r\prism\themes", "$r\prism\catpacks", "$r\prism\prismlauncher.cfg" "$dist\prism\"
Copy-Item "$dist\arquivos\fundo.jpg" "$dist\prism\catpacks\cobblecrashers\"
Copy-Item "$r\arte\logo-64.png" "$dist\prism\icons\cobblecrashers.png"
Copy-Item "$r\prism\instancia\*" "$dist\prism\instances\cobblecrashers\"
$pt = "$env:APPDATA\PrismLauncher\translations"
if (Test-Path "$pt\mmc_pt_BR.qm") { Copy-Item "$pt\mmc_pt_BR.qm", "$pt\index_v2.json" "$dist\prism\translations\" }

# Instalador: um arquivo só, com a pasta inteira dentro
$z = "$r\build\launcher.zip"
if (Test-Path $z) { Remove-Item $z }
Compress-Archive $dist $z
& $csc /nologo /codepage:65001 /optimize /target:winexe /out:"$r\dist\Instalar Cobble Crashers.exe" /win32icon:"$r\build\icone.ico" `
    /resource:"$z,launcher.zip" /resource:"$r\src\Instalador.xaml,Instalador.xaml" /resource:"$r\src\Estilos.xaml,Estilos.xaml" `
    /lib:"$wpf" /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll `
    /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll `
    "$r\src\Instalador.cs" "$r\src\Java.cs" "$r\src\Instalacao.cs" "$r\src\Visual.cs"
if ($LASTEXITCODE) { throw 'O instalador não compilou.' }
Write-Host "Pronto: $r\dist\Instalar Cobble Crashers.exe"
