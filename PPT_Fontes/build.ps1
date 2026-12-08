param([string]$OutputName = 'PPT_Fontes-1.4.exe')
$ErrorActionPreference = 'Stop'
$fontCompiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $fontCompiler)) { $fontCompiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path -LiteralPath $fontCompiler)) { throw 'O compilador do .NET Framework 4.8 não foi encontrado.' }
New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot 'dist') -Force | Out-Null
$fontSources = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' -File | Select-Object -ExpandProperty FullName
$fontOutput = Join-Path (Join-Path $PSScriptRoot 'dist') $OutputName
& $fontCompiler /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ "/out:$fontOutput" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll /reference:System.Xml.Linq.dll /reference:System.Web.Extensions.dll /reference:Microsoft.CSharp.dll $fontSources
if ($LASTEXITCODE -ne 0) { throw 'Falha na compilação do PPT Fontes.' }
Write-Output "Compilado: $fontOutput"
