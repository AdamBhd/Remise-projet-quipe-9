param(
    [string] $ArtifactsPath = (Join-Path ([System.IO.Path]::GetTempPath()) ('seawolf-context-checks-' + [Guid]::NewGuid().ToString('N')))
)
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'PlayerContextChecks\PlayerContextChecks.csproj'
# Uses production protocol/coordinator/resolver files. No editor, native microphone,
# game scene, PlayerPrefs or network peer is started by these device-free checks.
& dotnet run --project $project --artifacts-path $ArtifactsPath --verbosity quiet
if ($LASTEXITCODE -ne 0) { throw "Player-context checks failed ($LASTEXITCODE)." }
