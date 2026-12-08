$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$projectRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$destination = Join-Path $projectRoot 'tools\ffmpeg'
$expected = @{
  'ffmpeg.exe'='ED8F66CB877087A96F5BBB40A2944F0E764F2AD8870D5CB647360D912E62BC07'
  'ffprobe.exe'='DF0199F606FAA88E9AD192732A7C3987ACFB647663534C297772E17730611A08'
}
$ready = $true
foreach ($name in $expected.Keys) {
  $file = Join-Path $destination $name
  if (-not (Test-Path -LiteralPath $file) -or (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $expected[$name]) { $ready = $false }
}
if ($ready -and (Test-Path -LiteralPath (Join-Path $destination 'LICENSE')) -and (Test-Path -LiteralPath (Join-Path $destination 'README.txt'))) { Write-Output 'FFmpeg verificado.'; return }
$taskTemp = Join-Path $env:TEMP ('xum-ffmpeg-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $taskTemp -Force | Out-Null
$archive = Join-Path $taskTemp 'ffmpeg.zip'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
Write-Output 'Baixando a compilacao fixada do FFmpeg...'
Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/GyanD/codexffmpeg/releases/download/9.1/ffmpeg-9.1-essentials_build.zip' -OutFile $archive
if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne 'B9BBBB3ACECE000CBEEC994F856649354E52C773807841E78908374B24D658FD') { throw 'SHA-256 do FFmpeg nao confere.' }
Write-Output 'SHA-256 conferido. Extraindo os conversores...'
Expand-Archive -LiteralPath $archive -DestinationPath (Join-Path $taskTemp 'expanded')
$buildRoot = Join-Path $taskTemp 'expanded\ffmpeg-9.1-essentials_build'
New-Item -ItemType Directory -Path $destination -Force | Out-Null
foreach ($name in $expected.Keys) {
  $file = Join-Path $buildRoot ('bin\'+$name)
  if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $expected[$name]) { throw "Binario FFmpeg inesperado: $name" }
  Copy-Item -LiteralPath $file -Destination (Join-Path $destination $name) -Force
}
foreach ($name in @('LICENSE','README.txt')) { Copy-Item -LiteralPath (Join-Path $buildRoot $name) -Destination (Join-Path $destination $name) -Force }
Write-Output 'FFmpeg baixado e verificado.'
