$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $framework 'csc.exe'
$outputDirectory = Join-Path $root 'build\tests'
$outputFile = Join-Path $outputDirectory 'MaterialScreen.Tests.exe'
$fixture = Join-Path $root 'tests\fixtures\material_list_sample.txt'

New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null

$sources = @(
    (Join-Path $root 'src\Models.cs'),
    (Join-Path $root 'src\MaterialListParser.cs'),
    (Join-Path $root 'src\MaterialQueue.cs'),
    (Join-Path $root 'src\MaterialFileScanner.cs'),
    (Join-Path $root 'src\StateStore.cs'),
    (Join-Path $root 'src\WindowPlacement.cs'),
    (Join-Path $root 'src\DesktopShortcut.cs'),
    (Join-Path $root 'src\HotkeyConfig.cs'),
    (Join-Path $root 'src\GlobalHotkey.cs'),
    (Join-Path $root 'src\MinecraftTextureProvider.cs'),
    (Join-Path $root 'tests\Tests.cs')
)

$references = @(
    (Join-Path $framework 'System.dll'),
    (Join-Path $framework 'System.Core.dll'),
    (Join-Path $framework 'System.Drawing.dll'),
    (Join-Path $framework 'System.IO.Compression.dll'),
    (Join-Path $framework 'System.IO.Compression.FileSystem.dll'),
    (Join-Path $framework 'System.Web.Extensions.dll')
)

$arguments = @(
    '/nologo',
    '/target:exe',
    '/platform:anycpu',
    '/optimize+',
    '/codepage:65001',
    ('/out:' + $outputFile)
)
foreach ($reference in $references) {
    $arguments += ('/r:' + $reference)
}
$arguments += $sources

& $csc @arguments
if ($LASTEXITCODE -ne 0) {
    throw "Test build failed with exit code $LASTEXITCODE"
}

& $outputFile $fixture
if ($LASTEXITCODE -ne 0) {
    throw "Tests failed with exit code $LASTEXITCODE"
}
