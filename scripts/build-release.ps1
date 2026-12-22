# Builds build\WhatDidIDo-<version>-alpha-windows.zip: the game for Windows x86_64 (with its own .NET), README.txt and LICENSES.
# Needs: a .NET SDK, the Godot 4.7.2 .NET editor and its export templates (Editor > Manage Export Templates). No admin rights.
# Usage: powershell -ExecutionPolicy Bypass -File scripts\build-release.ps1 [-Godot <path to the Godot console exe>]
param([string]$Godot = "")
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$project = Join-Path $repo 'godot'

if (-not $Godot) {
    $Godot = Get-ChildItem "$env:ProgramFiles\Godot\Godot_v4.7.2-stable_mono_win64_console.exe" -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty FullName
}
if (-not $Godot -or -not (Test-Path $Godot)) { throw 'Godot 4.7.2 .NET not found; pass its console exe with -Godot.' }

$version = [regex]::Match((Get-Content "$project\project.godot" -Raw), 'config/version="([^"]+)"').Groups[1].Value
$preset = Get-Content "$project\export_presets.cfg" -Raw
if (-not $version -or -not $preset.Contains("application/product_version=""$version.0""")) { throw "project.godot says version '$version', export_presets.cfg says another one." }

$name = "WhatDidIDo-$version-alpha"
$folder = "$repo\build\$name"
$zip = "$repo\build\$name-windows.zip"
foreach ($old in $folder, $zip) { if (Test-Path $old) { Remove-Item $old -Recurse -Force -Confirm:$false } } # Godot would leave old files in there
New-Item -ItemType Directory -Force "$folder\LICENSES" | Out-Null

function Invoke-Checked([string]$what, [string]$exe, [string[]]$arguments) {
    Write-Host "$what..."
    $output = & $exe @arguments
    if ($LASTEXITCODE -ne 0) { $output | Write-Host; throw "$what failed ($LASTEXITCODE)." }
}
Invoke-Checked 'Building' 'dotnet' @('build', "$project\WhatDidIDo.Godot.csproj", '-v', 'q')
Invoke-Checked 'Importing' $Godot @('--headless', '--path', $project, '--import')
Invoke-Checked 'Exporting' $Godot @('--headless', '--path', $project, '--export-release', 'Windows x86_64', "$folder\WhatDidIDo.exe")
$runtime = "$folder\data_WhatDidIDo.Godot_windows_x86_64"
foreach ($needed in "$folder\WhatDidIDo.exe", "$folder\WhatDidIDo.pck", "$runtime\WhatDidIDo.Godot.dll", "$runtime\coreclr.dll") {
    if (-not (Test-Path $needed)) { throw "The export is not whole: $needed is missing." }
}

Write-Host 'Licences...'
Copy-Item "$repo\docs\release\README.txt" $folder
Copy-Item "$repo\LICENSE" "$folder\LICENSES\WhatDidIDo-code-MIT.txt"
Copy-Item "$repo\docs\release\key-art-and-music.txt" "$folder\LICENSES\Key-art-and-music.txt"
foreach ($pack in Get-ChildItem "$project\assets" -Directory) {
    if (Test-Path "$($pack.FullName)\License.txt") { Copy-Item "$($pack.FullName)\License.txt" "$folder\LICENSES\Kenney-$($pack.Name).txt" }
}
Invoke-Checked 'Godot licences' $Godot @('--headless', '--path', $project, '--script', "$PSScriptRoot\godot-licenses.gd", '--', "$folder\LICENSES\Godot-and-its-parts.txt")
# The notices of exactly the runtime that was packed: its version is in the build's own list of parts.
$dotnet = [regex]::Match((Get-Content "$runtime\WhatDidIDo.Godot.deps.json" -Raw), 'runtimepack\.Microsoft\.NETCore\.App\.Runtime\.win-x64/([\d.]+)').Groups[1].Value
$cache = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { "$env:USERPROFILE\.nuget\packages" }
Copy-Item "$cache\microsoft.netcore.app.runtime.win-x64\$dotnet\LICENSE.TXT" "$folder\LICENSES\DotNet-$dotnet.txt"
Copy-Item "$cache\microsoft.netcore.app.runtime.win-x64\$dotnet\THIRD-PARTY-NOTICES.TXT" "$folder\LICENSES\DotNet-$dotnet-third-party.txt"

Write-Host 'Zipping...'
& "$env:SystemRoot\System32\tar.exe" -a -c -f $zip -C "$repo\build" $name # Compress-Archive writes backslashes into the zip
if ($LASTEXITCODE -ne 0) { throw 'Zipping failed.' }
$file = Get-Item $zip
Write-Host "$zip"
Write-Host ("Size:    {0:N0} bytes ({1:N1} MB)" -f $file.Length, ($file.Length / 1MB))
Write-Host "SHA-256: $((Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant())"
