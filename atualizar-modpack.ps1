<#
Prepara um novo .mrpack para publicar na pasta modpack/ do repositório Git.
Uso:
  powershell -ExecutionPolicy Bypass -File atualizar-modpack.ps1 -Arquivo "C:\caminho\Cobble Crashers.mrpack"
  (ou deixe o .mrpack novo dentro da pasta modpack\ e rode sem parâmetros)
#>
param(
    [string]$Arquivo,
    [string]$Versao
)
$ErrorActionPreference = 'Stop'
$r = $PSScriptRoot
$modDir = Join-Path $r 'modpack'
New-Item -ItemType Directory -Force $modDir | Out-Null

if (-not $Arquivo) {
    $Arquivo = Get-ChildItem "$modDir\*.mrpack" -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -ne 'CobbleCrashers.mrpack' } |
        Sort-Object LastWriteTime | Select-Object -Last 1 -ExpandProperty FullName
}
if (-not $Arquivo -and (Test-Path "$r\pacotes")) {
    $Arquivo = Get-ChildItem "$r\pacotes\*.mrpack" -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime | Select-Object -Last 1 -ExpandProperty FullName
}
if (-not $Arquivo -or -not (Test-Path $Arquivo)) {
    throw "Informe -Arquivo com o caminho do .mrpack novo ou coloque-o em modpack\."
}

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$destino = Join-Path $modDir 'CobbleCrashers.mrpack'
$temp = "$destino.tmp"
if (Test-Path $temp) { Remove-Item -Force $temp }

$permitidos = 'mods/', 'resourcepacks/', 'config/', 'shaderpacks/', 'datapacks/', 'kubejs/', 'cobblemon/', 'showdown/'
$doJogador = 'options.txt', 'servers.dat', 'icon.png'

$inZip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path $Arquivo).Path)
$outZip = [IO.Compression.ZipFile]::Open($temp, [IO.Compression.ZipArchiveMode]::Create)
$incl = 0; $ign = 0
try {
    $idxEntry = $inZip.GetEntry('modrinth.index.json')
    if (-not $idxEntry) { throw 'Arquivo .mrpack inválido: falta modrinth.index.json.' }
    $sr = New-Object IO.StreamReader ($idxEntry.Open()), ([Text.Encoding]::UTF8)
    try { $idxJson = $sr.ReadToEnd() | ConvertFrom-Json } finally { $sr.Dispose() }
    if (-not $Versao) { $Versao = $idxJson.versionId }
    if (-not $Versao) { $Versao = '1.0.0' }

    foreach ($e in $inZip.Entries) {
        if ($e.FullName.EndsWith('/')) { continue }
        $norm = $e.FullName.Replace('\', '/')
        $manter = $false
        if ($norm -eq 'modrinth.index.json') {
            $manter = $true
        } elseif ($norm -match '^(client-)?overrides/(.+)$') {
            $rel = $Matches[2]
            if ($doJogador -contains $rel) { $manter = $true }
            else {
                foreach ($pref in $permitidos) {
                    if ($rel.StartsWith($pref, [StringComparison]::OrdinalIgnoreCase)) { $manter = $true; break }
                }
            }
        }
        if (-not $manter) { $ign++; continue }
        $de = $outZip.CreateEntry($norm, [IO.Compression.CompressionLevel]::Optimal)
        $sIn = $e.Open(); $sOut = $de.Open()
        try { $sIn.CopyTo($sOut) } finally { $sOut.Dispose(); $sIn.Dispose() }
        $incl++
    }
} finally {
    $outZip.Dispose()
    $inZip.Dispose()
}

if (Test-Path $destino) { Remove-Item -Force $destino }
Move-Item $temp $destino

$fi = Get-Item $destino
$mb = [math]::Round($fi.Length / 1MB, 2)
if ($mb -ge 99) {
    Write-Warning "O arquivo ficou com $mb MB (limite do GitHub é 100 MB). Considere hospedá-lo em uma GitHub Release e colocar o link no campo 'url' de modpack\versao.json."
}

$sha = (Get-FileHash -Algorithm SHA256 $destino).Hash.ToLowerInvariant()
$meta = [ordered]@{
    versao = $Versao
    arquivo = 'CobbleCrashers.mrpack'
    sha256 = $sha
    tamanho = $fi.Length
    atualizadoEm = (Get-Date -Format 'yyyy-MM-dd')
}
[IO.File]::WriteAllText((Join-Path $modDir 'versao.json'), ($meta | ConvertTo-Json -Depth 3), (New-Object Text.UTF8Encoding $false))

Write-Host "Modpack pronto em modpack\CobbleCrashers.mrpack ($mb MB, $incl arquivos, $ign pessoais ignorados)"
Write-Host "versao.json atualizado: versao=$Versao | sha256=$sha"
Write-Host "Agora faça commit e push para liberar a atualização para todos os jogadores!"
