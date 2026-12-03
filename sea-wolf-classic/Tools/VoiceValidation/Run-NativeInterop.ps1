param(
    [Parameter(Mandatory = $true)] [string] $UnityEditor,
    [string] $ProjectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path,
    [string] $FixtureUrl = 'http://127.0.0.1:17860',
    [switch] $RealBackend,
    [switch] $LegacyAgent,
    [ValidateSet('SameComputer', 'LocalNetwork')] [string] $ConnectionMode = 'SameComputer',
    [string] $LanServerAddress = '',
    [string] $Workspace = (Join-Path ([System.IO.Path]::GetTempPath()) ('seawolf-voice-interop-' + [Guid]::NewGuid().ToString('N')))
)
$ErrorActionPreference = 'Stop'
if ($RealBackend -and $LegacyAgent) { throw 'LegacyAgent is only for the isolated synthetic fixture.' }
if (-not (Test-Path -LiteralPath $UnityEditor -PathType Leaf)) { throw 'UnityEditor must point to the installed Unity executable.' }
if (Test-Path -LiteralPath $Workspace) { throw 'Choose a new empty workspace path. This helper never overwrites a test checkout.' }
$sourceRoot = Join-Path $ProjectRoot 'Assets\Scripts\Voice'
$sourceNames = @('PipecatClientConfig.cs', 'PipecatProtocol.cs', 'PipecatLanguageSync.cs', 'PipecatMicrophone.cs', 'PipecatVoiceClient.cs', 'PipecatPlayerContextSync.cs', 'PipecatVoiceLanguageRequests.cs', 'PipecatContextCatalog.cs')
foreach ($sourceName in $sourceNames) {
    if (-not (Test-Path -LiteralPath (Join-Path $sourceRoot $sourceName))) { throw "Missing source: $sourceName" }
}
New-Item -ItemType Directory -Path "$Workspace\Assets\Editor", "$Workspace\Assets\Voice", "$Workspace\Packages", "$Workspace\ProjectSettings" -Force | Out-Null
foreach ($sourceName in $sourceNames) { Copy-Item -LiteralPath (Join-Path $sourceRoot $sourceName) -Destination "$Workspace\Assets\Voice\$sourceName" }
Copy-Item -LiteralPath (Join-Path $ProjectRoot 'Assets\Scripts\ArcadeSettings.cs') -Destination "$Workspace\Assets\Voice\ArcadeSettings.cs"
Copy-Item -LiteralPath (Join-Path $ProjectRoot 'Assets\Scripts\GameEntry.cs') -Destination "$Workspace\Assets\Voice\GameEntry.cs"
Copy-Item -LiteralPath (Join-Path $ProjectRoot 'Assets\Scripts\GameCatalog.cs') -Destination "$Workspace\Assets\Voice\GameCatalog.cs"
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'VoiceCommandTestStub.cs') -Destination "$Workspace\Assets\Voice\PipecatVoiceCommands.cs"
$harnessName = if ($RealBackend) { 'PairedBackendChecks.cs' } else { 'NativeInteropChecks.cs' }
Copy-Item -LiteralPath (Join-Path $PSScriptRoot $harnessName) -Destination "$Workspace\Assets\Editor\SeaWolfClientInterop.cs"
Copy-Item -LiteralPath (Join-Path $ProjectRoot 'ProjectSettings\ProjectVersion.txt') -Destination "$Workspace\ProjectSettings\ProjectVersion.txt"
$manifest = @{
    dependencies = [ordered]@{
        'com.unity.webrtc' = '3.0.0'
        'com.unity.nuget.newtonsoft-json' = '3.2.2'
        'com.unity.modules.audio' = '1.0.0'
        'com.unity.modules.jsonserialize' = '1.0.0'
        'com.unity.modules.unitywebrequest' = '1.0.0'
        'com.unity.modules.xr' = '1.0.0'
    }
} | ConvertTo-Json -Depth 4
[System.IO.File]::WriteAllText("$Workspace\Packages\manifest.json", $manifest, [System.Text.UTF8Encoding]::new($false))
$logPath = Join-Path $Workspace 'Editor-interop.log'
$priorFixtureUrl = $env:SEAWOLF_WEBRTC_FIXTURE_URL
$priorLegacy = $env:SEAWOLF_TEST_LEGACY_AGENT
$priorMode = $env:SEAWOLF_TEST_CONNECTION_MODE
$priorHost = $env:SEAWOLF_TEST_LAN_HOST
try {
    $env:SEAWOLF_TEST_LEGACY_AGENT = if ($LegacyAgent) { '1' } else { '0' }
    $env:SEAWOLF_WEBRTC_FIXTURE_URL = $FixtureUrl.TrimEnd('/')
    $env:SEAWOLF_TEST_CONNECTION_MODE = $ConnectionMode
    $env:SEAWOLF_TEST_LAN_HOST = $LanServerAddress
    $process = Start-Process -FilePath $UnityEditor -ArgumentList @('-batchmode', '-nographics', '-force-audio', '-projectPath', ('"' + $Workspace + '"'), '-executeMethod', 'SeaWolfClientInterop.Run', '-logFile', ('"' + $logPath + '"')) -WindowStyle Hidden -PassThru
}
finally { $env:SEAWOLF_TEST_LEGACY_AGENT = $priorLegacy; $env:SEAWOLF_WEBRTC_FIXTURE_URL = $priorFixtureUrl; $env:SEAWOLF_TEST_CONNECTION_MODE = $priorMode; $env:SEAWOLF_TEST_LAN_HOST = $priorHost }
$resultName = if ($RealBackend) { 'paired-backend-result.txt' } else { 'client-interop-result.txt' }
[pscustomobject]@{ ProcessId = $process.Id; Workspace = $Workspace; Log = $logPath; Result = (Join-Path $Workspace $resultName) }
