$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if (Test-Path vendor/MOZA_SDK.dll) { throw 'Package from a clean source checkout without the RGB SDK.' }
    if (Test-Path release) { throw 'Use a clean checkout without previous publish output.' }
    ./build.ps1
    $version = (Get-Item release/CitizenFFB.exe).VersionInfo.ProductVersion
    if ($version -ne '0.4.0') { throw 'Unexpected version' }
    $zip = "CitizenFFB-v$version-win-x64-DirectInput.zip"
    $pack = New-Item -ItemType Directory -Path "obj/bundle-$([guid]::NewGuid())"
    Copy-Item release/CitizenFFB.exe,LICENSE,THIRD_PARTY.md,README.md,PRIVACY.md,SECURITY.md,CHANGELOG.md -Destination $pack.FullName
    Copy-Item docs,notices -Destination $pack.FullName -Recurse
    $cache = (Get-Content obj/project.assets.json -Raw | ConvertFrom-Json -AsHashtable).packageFolders.Keys | Select-Object -First 1
    foreach ($runtime in 'microsoft.netcore.app.runtime.win-x64','microsoft.windowsdesktop.app.runtime.win-x64') {
        $versionDir = Get-ChildItem (Join-Path $cache $runtime) -Directory | Where-Object Name -Match '^10\.0\.\d+$' |
            Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
        if (!$versionDir) { throw "Missing runtime notices for $runtime" }
        Get-ChildItem $versionDir.FullName -File | Where-Object Name -Match '^(LICENSE(\.TXT)?|THIRD-PARTY-NOTICES.TXT)$' |
            ForEach-Object { Copy-Item $_.FullName "$pack/notices/$runtime-$($_.Name)" }
    }
    Get-Content docs/RELEASE-v0.4.0.md -Raw | Set-Content "$pack/START-HERE.txt" -Encoding utf8
    Compress-Archive -Path "$pack/*" -DestinationPath $zip
    $check = "obj/check-$([guid]::NewGuid())"
    Expand-Archive $zip -DestinationPath $check
    $exe = Get-Item "$check/CitizenFFB.exe"
    $p = Start-Process -FilePath $exe.FullName -ArgumentList '--test' -WorkingDirectory $exe.DirectoryName -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput obj/package-test.txt
    Get-Content obj/package-test.txt
    if ($p.ExitCode -ne 0 -or !(Select-String -Path obj/package-test.txt -SimpleMatch 'Optional MOZA RGB SDK unavailable')) { throw 'Check failed for the extracted preview' }
    $hash = (Get-FileHash $zip).Hash.ToLowerInvariant()
    $notes = (Get-Content docs/RELEASE-v0.4.0.md -Raw) -replace '^#[^\n]+\s*',''
    "$notes`nSHA-256: $hash" | Set-Content obj/release-notes.md -Encoding utf8
} finally {
    Pop-Location
}
