[CmdletBinding()]
param(
    [switch]$Test,
    [switch]$Package
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Push-Location -LiteralPath $PSScriptRoot
try {
    $framework = @('Framework64', 'Framework') |
        ForEach-Object { Join-Path $env:WINDIR "Microsoft.NET\$_\v4.0.30319" } |
        Where-Object { Test-Path -LiteralPath (Join-Path $_ 'csc.exe') } |
        Select-Object -First 1
    if (!$framework) { throw '需要 Windows 和 .NET Framework 4.8，请检查本机的 csc.exe。' }
    $compiler = Join-Path $framework 'csc.exe'
    $sources = @(Get-ChildItem -LiteralPath src -Filter '*.cs' -File | Sort-Object Name |
        ForEach-Object { 'src\' + $_.Name })
    $options = @('/nologo', '/optimize+', '/codepage:65001', '/platform:anycpu',
        '/win32icon:assets\stockwatch.ico', "/lib:$framework\WPF",
        '/reference:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll,System.Web.Extensions.dll,System.Windows.Forms.dll,System.Drawing.dll')
    foreach ($name in 'orange','white','black','sheet0','sheet1','sheet2') {
        $options += "/resource:assets\cats\$name.png,$name"
    }
    New-Item -ItemType Directory -Path dist -Force | Out-Null
    & $compiler @options /target:winexe /out:dist\StockWatch.exe @sources
    if ($LASTEXITCODE -ne 0) { throw 'StockWatch compilation failed.' }
    Write-Host 'Built dist\StockWatch.exe'

    if ($Test) {
        New-Item -ItemType Directory -Path artifacts\smoke -Force | Out-Null
        & $compiler @options /target:exe /main:StockWatch.Smoke /out:artifacts\smoke\Smoke.exe @sources tests\Smoke.cs
        if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
        & .\artifacts\smoke\Smoke.exe
        if ($LASTEXITCODE -ne 0) { throw 'Offline checks failed.' }
    }

    if ($Package) {
        # Never archive the working directory or an existing user's configuration.
        $zip = 'dist\StockWatch-Windows.zip'
        Compress-Archive -LiteralPath @('dist\StockWatch.exe','docs\使用说明.txt') -DestinationPath $zip -Force
        $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  StockWatch-Windows.zip" | Set-Content -Encoding ASCII -LiteralPath "$zip.sha256"
        Write-Host "Packaged $zip"
    }
} finally {
    Pop-Location
}
