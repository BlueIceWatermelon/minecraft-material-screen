$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $framework 'csc.exe'
$outputDirectory = Join-Path $root 'build\ui'
$outputFile = Join-Path $outputDirectory 'MaterialScreen.UiSmoke.exe'
$screenshots = Join-Path $root 'build\qa'

New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
New-Item -ItemType Directory -Path $screenshots -Force | Out-Null

$references = @(
    (Join-Path $framework 'WPF\PresentationCore.dll'),
    (Join-Path $framework 'WPF\PresentationFramework.dll'),
    (Join-Path $framework 'WPF\WindowsBase.dll'),
    (Join-Path $framework 'System.Xaml.dll'),
    (Join-Path $framework 'System.dll'),
    (Join-Path $framework 'System.Core.dll'),
    (Join-Path $framework 'System.Drawing.dll'),
    (Join-Path $framework 'System.IO.Compression.dll'),
    (Join-Path $framework 'System.IO.Compression.FileSystem.dll'),
    (Join-Path $framework 'System.Web.Extensions.dll')
)

$sources = Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' |
    Where-Object { $_.Name -ne 'Program.cs' } |
    Sort-Object Name |
    ForEach-Object { $_.FullName }
$sources += Join-Path $root 'tests\UiSmoke.cs'

$arguments = @(
    '/nologo',
    '/target:exe',
    '/platform:anycpu',
    '/optimize+',
    '/codepage:65001',
    '/main:UiSmoke',
    ('/out:' + $outputFile),
    ('/resource:' + (Join-Path $root 'src\UI.xaml') + ',MaterialScreen.UI.xaml')
)
foreach ($reference in $references) {
    $arguments += ('/r:' + $reference)
}
$arguments += $sources

& $csc @arguments
if ($LASTEXITCODE -ne 0) {
    throw "UI smoke build failed with exit code $LASTEXITCODE"
}

& $outputFile $screenshots
if ($LASTEXITCODE -ne 0) {
    throw "UI smoke failed with exit code $LASTEXITCODE"
}
