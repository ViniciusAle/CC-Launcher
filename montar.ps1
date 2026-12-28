<#
Monta em dist\ a pasta portátil do Cobble Crashers (base Freesm Launcher) e o instalador "Instalar Cobble Crashers.exe".
  -Pacote          Opcional: caminho do .mrpack (preferencial) ou .zip de instância Prism/Freesm (padrão: o mais novo em pacotes\).
  -Base            Pasta do Freesm Launcher para Windows (padrão: base\freesm ou FreesmLauncher instalado no computador).
  -SomentePreview  Compila apenas a interface sem exigir o binário do Freesm nem empacotar o instalador.
#>
param(
    [string]$Pacote,
    [string]$Base,
    [switch]$SomentePreview
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$r = $PSScriptRoot
$dist = "$r\dist\CobbleCrashers"
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$wpf = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF"

if (-not $Pacote -and (Test-Path "$r\pacotes")) {
    $Pacote = Get-ChildItem "$r\pacotes\*.mrpack" -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime | Select-Object -Last 1 -ExpandProperty FullName
    if (-not $Pacote) {
        $Pacote = Get-ChildItem "$r\pacotes\*.zip" -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTime | Select-Object -Last 1 -ExpandProperty FullName
    }
}

if (-not $SomentePreview) {
    if (-not $Base) {
        $Base = "$r\base\freesm"
        if (-not (Test-Path "$Base\freesmlauncher.exe")) { $Base = "$env:LOCALAPPDATA\Programs\FreesmLauncher" }
    }
    if (-not (Test-Path "$Base\freesmlauncher.exe")) {
        throw "Não encontrei o Freesm Launcher em '$Base'. Extraia o Freesm Launcher portátil para 'base\freesm' (ou passe -Base)."
    }
}

Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

# Valida light.txt contra o modpack antes de montar
if ($Pacote -and (Test-Path $Pacote) -and (Test-Path "$r\light.txt")) {
    $zipCheck = [IO.Compression.ZipFile]::OpenRead($Pacote)
    try {
        $listaArquivos = @()
        $idxEntry = $zipCheck.GetEntry('modrinth.index.json')
        if ($idxEntry) {
            $leitor = New-Object IO.StreamReader ($idxEntry.Open()), ([Text.Encoding]::UTF8)
            try { $idxJson = $leitor.ReadToEnd() | ConvertFrom-Json } finally { $leitor.Dispose() }
            $listaArquivos += @($idxJson.files | ForEach-Object { $_.path })
            $listaArquivos += @($zipCheck.Entries.FullName | Where-Object { $_ -match '^(client-)?overrides/' } | ForEach-Object { $_ -replace '^(client-)?overrides/', '' })
        } else {
            $listaArquivos += @($zipCheck.Entries.FullName | Where-Object { $_ -like 'minecraft/*' } | ForEach-Object { $_.Substring(10) })
        }
    } finally { $zipCheck.Dispose() }

    $nomes = $listaArquivos | Where-Object { $_ -match '^(mods|resourcepacks)/[^/]+' } | ForEach-Object { $_.Split('/')[1] } | Sort-Object -Unique
    $precisa = 'ccclient', 'ccloading', 'cobblemon', 'mega_showdown', 'accessories', 'architectury', 'geckolib', 'kotlinforforge', 'owo-lib'
    $fora = @(foreach ($l in [IO.File]::ReadAllLines("$r\light.txt")) {
        $l = $l.Trim(); if (-not $l -or $l.StartsWith('#')) { continue }
        $achou = @($nomes | Where-Object { $_.IndexOf($l, [StringComparison]::OrdinalIgnoreCase) -ge 0 })
        if (-not $achou) { throw "light.txt: nenhum arquivo do modpack tem '$l' no nome." }
        foreach ($a in $achou) {
            if ($a -like '*.jar' -and ($precisa | Where-Object { $a.StartsWith($_, [StringComparison]::OrdinalIgnoreCase) })) {
                throw "light.txt: '$l' desligaria $a, e o servidor precisa dele."
            }
        }
        $achou
    }) | Sort-Object -Unique
    Write-Host "Desligados na Versão Light: $($fora -join ', ')"
}

# Nunca apaga uma pasta de saída que já tenha contas salvas dentro
if (Test-Path "$dist\freesm\accounts.json") {
    throw "$dist já possui accounts.json. Mova ou apague essa pasta antes de montar novamente."
}
if (Test-Path $dist) { Remove-Item -Recurse -Force $dist }
New-Item -ItemType Directory -Force "$dist\arquivos", "$dist\freesm\instances\cobblecrashers", "$dist\freesm\icons", "$dist\freesm\translations", "$r\build" | Out-Null

# Arte: fundo em JPG otimizado e ícone .ico multi-resolução
$jpg = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
$q = New-Object Drawing.Imaging.EncoderParameters 1
$q.Param[0] = New-Object Drawing.Imaging.EncoderParameter ([Drawing.Imaging.Encoder]::Quality), 90L
$img = [Drawing.Image]::FromFile("$r\arte\fundo-original.jpg")
$img.Save("$dist\arquivos\fundo.jpg", $jpg, $q)
$img.Dispose()

$logo = [Drawing.Image]::FromFile("$r\arte\logo.png")
$png = @(foreach ($t in 256, 64, 48, 32, 16) {
    $b = New-Object Drawing.Bitmap $t, $t
    $g = [Drawing.Graphics]::FromImage($b)
    $g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.DrawImage($logo, 0, 0, $t, $t)
    $g.Dispose()
    $m = New-Object IO.MemoryStream
    $b.Save($m, [Drawing.Imaging.ImageFormat]::Png)
    $b.Dispose()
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

# Compila o launcher WPF
& $csc /nologo /codepage:65001 /optimize /target:winexe /out:"$dist\Cobble Crashers.exe" /win32icon:"$r\build\icone.ico" `
    /resource:"$r\src\Janela.xaml,Janela.xaml" /resource:"$r\src\Estilos.xaml,Estilos.xaml" /lib:"$wpf" `
    /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll `
    /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll `
    "$r\src\Config.cs" "$r\src\Launcher.cs" "$r\src\Memoria.cs" "$r\src\Contas.cs" "$r\src\Pacote.cs" "$r\src\Instalacao.cs" "$r\src\Visual.cs"
if ($LASTEXITCODE) { throw 'O Cobble Crashers Launcher não compilou.' }

Copy-Item "$r\arte\logo.png" "$dist\arquivos\"
if (Test-Path "$r\light.txt") { Copy-Item "$r\light.txt" "$dist\arquivos\" }
Copy-Item "$r\LEIA-ME.txt" $dist

# Freesm portátil: copia apenas binários/DLLs, tema, tradução pt_BR e instância única
if (-not $SomentePreview) {
    $programa = '*.dll', 'freesmlauncher*.exe', 'qt.conf', 'qtlogging.ini', 'iconengines', 'imageformats', 'jars', 'platforms', 'styles', 'tls', 'vc_redist'
    foreach ($p in $programa) { Copy-Item -Recurse "$Base\$p" "$dist\freesm\" -ErrorAction SilentlyContinue }
}
Set-Content -Encoding ascii "$dist\freesm\portable.txt" ''
foreach ($antigo in 'Prism Launcher', 'PolyMC', 'MultiMC', 'PineconeMC') {
    Set-Content -Encoding ascii "$dist\freesm\${antigo}_nomigrate.txt" ''
}
Copy-Item -Recurse "$r\freesm\themes", "$r\freesm\catpacks", "$r\freesm\freesmlauncher.cfg" "$dist\freesm\"
if (Test-Path "$r\freesm\translations") {
    Copy-Item "$r\freesm\translations\*" "$dist\freesm\translations\" -ErrorAction SilentlyContinue
}
Copy-Item "$dist\arquivos\fundo.jpg" "$dist\freesm\catpacks\cobblecrashers\"
Copy-Item "$r\arte\logo.png" "$dist\freesm\icons\cobblecrashers.png"
Copy-Item "$r\freesm\instancia\*" "$dist\freesm\instances\cobblecrashers\"

# Empacota o modpack único (.mrpack ou .zip) filtrando arquivos pessoais/cache (saves, screenshots, .mixin.out, debug, xaero)
$permitidos = 'mods/', 'resourcepacks/', 'config/', 'shaderpacks/', 'datapacks/', 'kubejs/', 'cobblemon/', 'showdown/'
$doJogador = 'options.txt', 'servers.dat', 'icon.png'

if ($Pacote -and (Test-Path $Pacote)) {
    $ehMrpack = $Pacote.EndsWith('.mrpack', [StringComparison]::OrdinalIgnoreCase)
    $outPath = if ($ehMrpack) { "$dist\arquivos\pacote.mrpack" } else { "$dist\arquivos\pacote.zip" }
    Write-Host "Filtrando modpack (removendo saves, screenshots, debug e cache pessoal): $Pacote"

    $inZip = [IO.Compression.ZipFile]::OpenRead($Pacote)
    $outZip = [IO.Compression.ZipFile]::Open($outPath, [IO.Compression.ZipArchiveMode]::Create)
    $incluidos = 0; $ignorados = 0
    try {
        if (-not $ehMrpack) {
            $mmc = $inZip.GetEntry('mmc-pack.json')
            if ($mmc) { [IO.Compression.ZipFileExtensions]::ExtractToFile($mmc, "$dist\freesm\instances\cobblecrashers\mmc-pack.json", $true) }
        }
        foreach ($e in $inZip.Entries) {
            if ($e.FullName.EndsWith('/')) { continue }
            $norm = $e.FullName.Replace('\', '/')
            $manter = $false
            if ($ehMrpack -and $norm -eq 'modrinth.index.json') {
                $manter = $true
            } else {
                $rel = $null
                if ($ehMrpack) {
                    if ($norm -match '^(client-)?overrides/(.+)$') { $rel = $Matches[2] }
                } else {
                    if ($norm.StartsWith('minecraft/', [StringComparison]::OrdinalIgnoreCase)) { $rel = $norm.Substring(10) }
                }
                if ($rel) {
                    if ($doJogador -contains $rel) { $manter = $true }
                    else {
                        foreach ($pref in $permitidos) {
                            if ($rel.StartsWith($pref, [StringComparison]::OrdinalIgnoreCase)) { $manter = $true; break }
                        }
                    }
                }
            }
            if (-not $manter) { $ignorados++; continue }
            $destEntry = $outZip.CreateEntry($norm, [IO.Compression.CompressionLevel]::Fastest)
            $sIn = $e.Open(); $sOut = $destEntry.Open()
            try { $sIn.CopyTo($sOut) } finally { $sOut.Dispose(); $sIn.Dispose() }
            $incluidos++
        }
    } finally {
        $outZip.Dispose()
        $inZip.Dispose()
    }
    $mb = [math]::Round((Get-Item $outPath).Length / 1MB, 2)
    Write-Host "Modpack empacotado: $incluidos arquivos incluídos, $ignorados pessoais/cache ignorados ($mb MB)."
} else {
    Write-Host "Aviso: nenhum .mrpack ou .zip encontrado em pacotes\."
}

if ($SomentePreview) {
    Write-Host "Preview compilado com sucesso em: $dist\Cobble Crashers.exe"
    exit 0
}

# Empacota o instalador de arquivo único
$z = "$r\build\launcher.zip"
if (Test-Path $z) { Remove-Item $z }
Write-Host "Gerando instalador único..."
$destZip = [IO.Compression.ZipFile]::Open($z, [IO.Compression.ZipArchiveMode]::Create)
try {
    $baseLen = (Resolve-Path $dist).Path.Length + 1
    foreach ($f in Get-ChildItem -Recurse -File $dist) {
        $rel = $f.FullName.Substring($baseLen).Replace('\', '/')
        $lvl = if ($rel.EndsWith('.zip') -or $rel.EndsWith('.mrpack') -or $rel.EndsWith('.jpg') -or $rel.EndsWith('.png')) {
            [IO.Compression.CompressionLevel]::NoCompression
        } else {
            [IO.Compression.CompressionLevel]::Optimal
        }
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($destZip, $f.FullName, "CobbleCrashers/$rel", $lvl) | Out-Null
    }
} finally {
    $destZip.Dispose()
}

& $csc /nologo /codepage:65001 /optimize /target:winexe /out:"$r\dist\Instalar Cobble Crashers.exe" /win32icon:"$r\build\icone.ico" `
    /resource:"$z,launcher.zip" /resource:"$r\src\Instalador.xaml,Instalador.xaml" /resource:"$r\src\Estilos.xaml,Estilos.xaml" `
    /lib:"$wpf" /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.Windows.Forms.dll `
    /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll `
    "$r\src\Config.cs" "$r\src\Instalador.cs" "$r\src\Java.cs" "$r\src\Instalacao.cs" "$r\src\Visual.cs"
if ($LASTEXITCODE) { throw 'O instalador não compilou.' }

$exeMb = [math]::Round((Get-Item "$r\dist\Instalar Cobble Crashers.exe").Length / 1MB, 2)
Write-Host "Pronto: $r\dist\Instalar Cobble Crashers.exe ($exeMb MB)"
Write-Host "Pasta portátil: $dist\Cobble Crashers.exe"
