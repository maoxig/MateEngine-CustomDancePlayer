param([Parameter(Mandatory=$true)][string]$StbDirectory)
$ErrorActionPreference='Stop'
# https://github.com/nothings/stb commit 21866938dc8288aec83f31bb02e655a0d3847cd7
$source = Join-Path $StbDirectory 'stb_vorbis.c'
$normalized = [IO.File]::ReadAllText($source).Replace("`r`n","`n")
$sha = [Security.Cryptography.SHA256]::Create()
try { $hash = [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($normalized))).Replace('-','') }
finally { $sha.Dispose() }
if ($hash -ne '97a8febc738e6a29fafc8d8bc557c7f17ad3db7ba6544485f59395cc6008b764') { throw 'Unexpected stb_vorbis.c version' }
$out = Join-Path $PSScriptRoot '../resources/runtime/cdp_vorbis.dll'
& gcc -m64 -std=c99 -O3 -DNDEBUG -shared -static-libgcc -s "-Wl,--no-insert-timestamp" "-I$StbDirectory" "$PSScriptRoot/cdp_vorbis.c" -o $out
if ($LASTEXITCODE) { throw 'Failed to build the x64 decoder with MinGW GCC' }
Get-FileHash -LiteralPath $out
