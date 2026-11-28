$ErrorActionPreference = 'Stop'

$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'Windows .NET Framework C# compiler was not found.'
}

$sourceFolder = Join-Path $PSScriptRoot 'src'
$sources = Get-ChildItem -LiteralPath $sourceFolder -Filter '*.cs' -File |
    Select-Object -ExpandProperty FullName
$icon = Join-Path $sourceFolder 'Todo.ico'
$manifest = Join-Path $sourceFolder 'Todo.manifest'
$output = Join-Path $PSScriptRoot 'Todo.exe'
$compilerArguments = @(
    '/nologo', '/target:winexe', '/optimize+', '/warnaserror', '/codepage:65001',
    '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Runtime.Serialization.dll',
    "/win32icon:$icon", "/win32manifest:$manifest", "/out:$output"
) + $sources

& $compiler @compilerArguments
if ($LASTEXITCODE -ne 0) {
    throw "Todo build failed with exit code $LASTEXITCODE."
}

Get-Item -LiteralPath $output
