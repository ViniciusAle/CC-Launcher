# Compila e executa os testes unitários do Cobble Crashers Launcher (base Freesm).
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
New-Item -ItemType Directory -Force "$PSScriptRoot\build" | Out-Null
& $csc /nologo /codepage:65001 /out:"$PSScriptRoot\build\testes.exe" `
    /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Web.Extensions.dll /r:System.Xml.dll /r:Microsoft.CSharp.dll `
    "$PSScriptRoot\src\Config.cs" "$PSScriptRoot\src\Atualizador.cs" "$PSScriptRoot\src\Midia.cs" "$PSScriptRoot\src\Logs.cs" "$PSScriptRoot\src\Memoria.cs" "$PSScriptRoot\src\Contas.cs" "$PSScriptRoot\src\Pacote.cs" "$PSScriptRoot\src\Instalacao.cs" "$PSScriptRoot\src\Java.cs" "$PSScriptRoot\testes\Testes.cs"
if ($LASTEXITCODE) { throw 'Os testes não compilaram.' }
& "$PSScriptRoot\build\testes.exe"
exit $LASTEXITCODE
