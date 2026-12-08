param([string]$Screenshot)
$ErrorActionPreference = 'Stop'
$testRoot = Split-Path -Parent $PSScriptRoot
$fontCompiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$testSources = @(Get-ChildItem -LiteralPath (Join-Path $testRoot 'src') -Filter '*.cs' -File | Select-Object -ExpandProperty FullName) + (Join-Path $PSScriptRoot 'FontTests.cs')
$testOutput = Join-Path $testRoot 'dist\FontTests.exe'
New-Item -ItemType Directory -Path (Split-Path -Parent $testOutput) -Force | Out-Null
& $fontCompiler /nologo /codepage:65001 /target:exe /main:FontTests "/out:$testOutput" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll /reference:System.Xml.Linq.dll /reference:System.Web.Extensions.dll /reference:Microsoft.CSharp.dll $testSources
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar os testes.' }
if ($Screenshot) { & $testOutput $Screenshot } else { & $testOutput }
if ($LASTEXITCODE -ne 0) { throw 'Falha nos testes.' }
