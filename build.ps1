$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    dotnet publish CitizenFFB.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o release
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
    $app = Join-Path $PSScriptRoot 'release/CitizenFFB.exe'
    $report = Join-Path $PSScriptRoot 'obj/offline-test.txt'
    $test = Start-Process -FilePath $app -ArgumentList '--test' -RedirectStandardOutput $report -WindowStyle Hidden -Wait -PassThru
    Get-Content -LiteralPath $report
    if ($test.ExitCode -ne 0) { throw 'Offline checks failed' }
} finally {
    Pop-Location
}
