$ErrorActionPreference = 'Stop'

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path $csc)) {
    throw 'csc.exe not found. .NET Framework 4.x is required.'
}

$source = Join-Path $PSScriptRoot 'src\OnOffApp.cs'
$icon = Join-Path $PSScriptRoot 'assets\app.ico'
$output = Join-Path $PSScriptRoot 'ONOFF.exe'

& $csc /nologo /codepage:65001 /target:winexe /optimize+ /out:"$output" `
    /win32icon:"$icon" /resource:"$icon",OnOff.app.ico `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "$source"

if ($LASTEXITCODE -ne 0) {
    throw 'Build failed.'
}

Write-Host "Build succeeded: $output"
