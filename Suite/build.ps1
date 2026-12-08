param([string]$Version = '3.0.0', [string]$OutputName = 'XumPPTOptimizer.exe')
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'Use uma versão no formato 3.0.0.' }
$projectRoot = Split-Path -Parent $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw 'O compilador do .NET Framework 4.8 não foi encontrado.' }
$generated = Join-Path $PSScriptRoot '.build'
New-Item -ItemType Directory -Path $generated -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $projectRoot 'dist') -Force | Out-Null
$versionFile = Join-Path $generated 'BuildVersion.cs'
$versionSource = @"
using System.Reflection;
[assembly: AssemblyTitle("Xum PPT Optimizer")]
[assembly: AssemblyCompany("XumWorks")]
[assembly: AssemblyProduct("Xum PPT Optimizer")]
[assembly: AssemblyVersion("$Version.0")]
[assembly: AssemblyFileVersion("$Version.0")]
namespace XumPptOptimizer { internal static class BuildVersion { public const string Value = "$Version"; } }
"@
[IO.File]::WriteAllText($versionFile,$versionSource,[Text.Encoding]::UTF8)
$sources = @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'src') -Filter '*.cs' -File | Select-Object -ExpandProperty FullName)
$sources += @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'PPT_Fontes\src') -Filter '*.cs' -File | Select-Object -ExpandProperty FullName)
$sources += @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' -File | Select-Object -ExpandProperty FullName)
$sources += $versionFile
$output = Join-Path (Join-Path $projectRoot 'dist') $OutputName
& $compiler /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ /main:XumPptOptimizer.Program "/out:$output" "/win32icon:$(Join-Path $PSScriptRoot 'assets\app.ico')" "/resource:$(Join-Path $PSScriptRoot 'assets\app-icon.png'),Xum.Brand.png" "/resource:$(Join-Path $PSScriptRoot 'assets\app.ico'),Xum.App.ico" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:Microsoft.CSharp.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll /reference:System.Xml.Linq.dll /reference:System.Web.Extensions.dll $sources
if ($LASTEXITCODE -ne 0) { throw 'Falha na compilação do Xum PPT Optimizer.' }
Write-Output "Compilado: $output | Versão $Version"
