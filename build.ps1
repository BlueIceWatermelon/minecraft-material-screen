[CmdletBinding()]
param(
    [switch]$TestBuild
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $framework 'csc.exe'
$icon = Join-Path $root 'assets\app.ico'
$manifest = Join-Path $root 'assets\app.manifest'
$xaml = Join-Path $root 'src\UI.xaml'

if (-not (Test-Path -LiteralPath $csc)) {
    throw "找不到 .NET Framework 4.x 编译器：$csc"
}

if (-not (Test-Path -LiteralPath $icon)) {
    throw "找不到图标 $icon，请先运行 python tools/make_icon.py"
}

$references = @(
    'WPF\PresentationCore.dll',
    'WPF\PresentationFramework.dll',
    'WPF\WindowsBase.dll',
    'System.Xaml.dll',
    'System.dll',
    'System.Core.dll',
    'System.Drawing.dll',
    'System.IO.Compression.dll',
    'System.IO.Compression.FileSystem.dll',
    'System.Web.Extensions.dll'
) | ForEach-Object { Join-Path $framework $_ }

foreach ($reference in $references) {
    if (-not (Test-Path -LiteralPath $reference)) {
        throw "缺少编译引用：$reference"
    }
}

if ($TestBuild) {
    $outputDirectory = Join-Path $root 'build\test'
    $outputFile = Join-Path $outputDirectory '材料小屏-test.exe'
} else {
    $outputDirectory = Join-Path $root 'dist'
    $outputFile = Join-Path $outputDirectory '材料小屏.exe'
}

New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null

$sources = Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' |
    Sort-Object Name |
    ForEach-Object { $_.FullName }

$arguments = @(
    '/nologo',
    '/target:winexe',
    '/platform:anycpu',
    '/optimize+',
    '/codepage:65001',
    ('/out:' + $outputFile),
    ('/win32icon:' + $icon),
    ('/win32manifest:' + $manifest),
    ('/resource:' + $xaml + ',MaterialScreen.UI.xaml')
)

if ($TestBuild) {
    $arguments += '/define:TEST_BUILD'
}

foreach ($reference in $references) {
    $arguments += ('/r:' + $reference)
}

$arguments += $sources

& $csc @arguments
if ($LASTEXITCODE -ne 0) {
    throw "编译失败，退出码 $LASTEXITCODE"
}

$size = (Get-Item -LiteralPath $outputFile).Length
Write-Host ("已生成 {0}（{1:N0} 字节）" -f $outputFile, $size)
