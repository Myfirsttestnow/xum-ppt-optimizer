$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'src') -Filter '*.cs' -File | Select-Object -ExpandProperty FullName)
$sources += @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'PPT_Fontes\src') -Filter '*.cs' -File | Select-Object -ExpandProperty FullName)
$sources += @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'Suite\src') -Filter '*.cs' -File | Select-Object -ExpandProperty FullName)
$sources += Join-Path $PSScriptRoot 'PublicUpdateProbe.cs'
$folder = Join-Path $projectRoot ('packaging\public-updates-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $folder -Force | Out-Null
$probe = Join-Path $folder 'PublicUpdateProbe.exe'
& $compiler /nologo /codepage:65001 /target:exe /main:PublicUpdateProbe "/out:$probe" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:Microsoft.CSharp.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll /reference:System.Xml.Linq.dll /reference:System.Web.Extensions.dll $sources
if ($LASTEXITCODE -ne 0) { throw 'Public update probe compilation failed.' }
foreach ($mode in @('installer','portable')) {
  & $probe (Join-Path $folder $mode) $mode
  if ($LASTEXITCODE -ne 0) { throw "Public update verification failed: $mode" }
}
