param(
    [string] $ProjectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path,
    [string] $UnityEditorData,
    [string] $ResponseFile,
    [string] $Workspace = (Join-Path ([System.IO.Path]::GetTempPath()) ('seawolf-context-compile-' + [Guid]::NewGuid().ToString('N')))
)
$ErrorActionPreference = 'Stop'
if (-not $UnityEditorData) {
    $versionLine = Get-Content -LiteralPath (Join-Path $ProjectRoot 'ProjectSettings\ProjectVersion.txt') | Select-Object -First 1
    $version = $versionLine.Split(':')[1].Trim()
    $UnityEditorData = Join-Path $env:ProgramFiles "Unity\Hub\Editor\$version\Editor\Data"
}
if (-not $ResponseFile) {
    $ResponseFile = Get-ChildItem -Path (Join-Path $ProjectRoot 'Library\Bee\artifacts\*\Assembly-CSharp.rsp') |
        Where-Object { $_.FullName -match 'E\.dag' } | Sort-Object LastWriteTimeUtc -Descending |
        Select-Object -First 1 -ExpandProperty FullName
}
if (-not $ResponseFile -or -not (Test-Path -LiteralPath $ResponseFile)) { throw 'An existing Unity editor compile response file is required; import the project first.' }
$compiler = Get-ChildItem -Path (Join-Path $UnityEditorData 'DotNetSdk\sdk\*\Roslyn\bincore\csc.dll') | Select-Object -First 1 -ExpandProperty FullName
$runtime = Join-Path $UnityEditorData 'NetCoreRuntime\dotnet.exe'
if (-not $compiler -or -not (Test-Path -LiteralPath $runtime)) { throw 'Unity compiler/runtime not found.' }
if (Test-Path -LiteralPath $Workspace) { throw 'Choose a fresh workspace for compiler output.' }
if (Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets') -Recurse -Filter '*.asmdef') { throw 'This helper expects the current single runtime assembly; use Unity for custom assembly layouts.' }
New-Item -ItemType Directory -Path $Workspace | Out-Null
$response = Join-Path $Workspace 'runtime.rsp'
$assembly = (Join-Path $Workspace 'Assembly-CSharp.dll').Replace('\','/')
$lines = Get-Content -LiteralPath $ResponseFile | Where-Object {
    $_ -notmatch '^-out:|^-refout:|^-analyzer:|^-additionalfile:|^"?Assets/.*\.cs"?$'
}
$lines = @('-out:"' + $assembly + '"') + $lines
foreach ($source in (Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets') -Recurse -Filter '*.cs')) {
    if ($source.FullName -notmatch '[\\/]Editor[\\/]') { $lines += '"' + $source.FullName.Replace('\','/') + '"' }
}
[System.IO.File]::WriteAllLines($response,$lines,[System.Text.UTF8Encoding]::new($false))
$log = Join-Path $Workspace 'compiler.log'
Push-Location $ProjectRoot
try { & $runtime $compiler ('@' + $response) *> $log; $result = $LASTEXITCODE }
finally { Pop-Location }
if ($result -ne 0) { Get-Content -LiteralPath $log -Tail 50; throw "C# compile failed; see $log" }
[pscustomobject]@{ Passed = $true; Assembly = $assembly; Log = $log; Scope = 'C# compilation only; no Unity import or scene execution' }
