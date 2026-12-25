#Requires -Version 7.2
[CmdletBinding()]
param([switch]$CheckDevice)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if (-not $IsWindows -or ![Environment]::Is64BitProcess) {
    throw 'Run the build in 64-bit PowerShell on Windows.'
}

function Invoke-GlideTest([string]$Executable, [string[]]$Parameters) {
    $process = Start-Process -FilePath $Executable -ArgumentList $Parameters -WindowStyle Hidden -WorkingDirectory $PSScriptRoot -PassThru
    try {
        if (!$process.WaitForExit(30000)) {
            $process.Kill()
            throw "Timed out running $Parameters"
        }
        if ($process.ExitCode -ne 0) {
            if ($Parameters[0] -eq '--render') {
                Get-Content -LiteralPath ($Parameters[1] + '.issues') -ErrorAction SilentlyContinue
            }
            throw "Failed $Parameters with exit code $($process.ExitCode)"
        }
        Write-Host "PASS $Parameters"
    } finally {
        $process.Dispose()
    }
}

Push-Location $PSScriptRoot
try {
    $version = ([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup.Version
    $out = 'artifacts/release'
    $publish = "$out/publish"
    $null = New-Item -Type Directory -Force $publish
    dotnet run --project tests/GlideMouse.Tests -c Release
    if ($LASTEXITCODE) { throw 'Tests failed' }

    dotnet publish src/GlideMouse -c Release -r win-x64 --self-contained true -o $publish -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true
    if ($LASTEXITCODE) { throw 'Publishing failed' }
    $exe = (Resolve-Path "$publish/GlideMouse.exe").Path
    Invoke-GlideTest $exe @('--smoke')
    if ($CheckDevice) { Invoke-GlideTest $exe @('--check-device') }
    foreach ($size in @('954 691 2015', '1070 759 2015', '1528 815 2015', '1391 986 2009', '1900 840 2024', '1110 920 2015')) {
        $png = "$out/layout-$($size.Replace(' ','-')).png"
        Invoke-GlideTest $exe (@('--render', $png) + $size.Split(' '))
    }
    $name = "GlideMouse-$version-win-x64.zip"
    $zip = "$out/$name"
    # Include the terms for the exact runtime packs resolved during publish.
    $assets = Get-Content src/GlideMouse/obj/project.assets.json -Raw | ConvertFrom-Json -AsHashtable
    foreach ($pack in @('Microsoft.NETCore.App', 'Microsoft.WindowsDesktop.App')) {
        $id = "$pack.Runtime.win-x64"
        $dependency = $assets.project.frameworks.Values.downloadDependencies | Where-Object name -EQ $id
        $patch = $dependency.version.TrimStart('[').Split(',')[0]
        $dir = $assets.packageFolders.Keys | ForEach-Object { Join-Path $_ "$id/$patch" } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
        $license = if ($pack -eq 'Microsoft.NETCore.App') { 'LICENSE.TXT' } else { 'LICENSE' }
        Copy-Item -LiteralPath "$dir/$license" -Destination "$out/$pack-LICENSE.txt"
        if (Test-Path "$dir/THIRD-PARTY-NOTICES.TXT") {
            Copy-Item -LiteralPath "$dir/THIRD-PARTY-NOTICES.TXT" -Destination "$out/THIRD-PARTY-NOTICES.txt"
        }
    }
    $files = @($exe, 'README.md', 'LICENSE', "$out/Microsoft.NETCore.App-LICENSE.txt", "$out/Microsoft.WindowsDesktop.App-LICENSE.txt", "$out/THIRD-PARTY-NOTICES.txt")
    Compress-Archive -LiteralPath $files -DestinationPath $zip -Force
    $hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $name" | Set-Content "$out/SHA256SUMS.txt" -Encoding ascii
    Write-Host "$zip ($hash)"
} finally {
    Pop-Location
}
