[CmdletBinding()]
param(
    [string]$AssetsSource,
    [string]$SdkTools = (Join-Path $env:ProgramFiles 'Azure Kinect Body Tracking SDK\tools')
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$vendor = @('AzureKinectExamples.meta','AzureKinectExamples/KinectScripts','AzureKinectExamples/KinectScripts.meta','AzureKinectExamples/Resources','AzureKinectExamples/Resources.meta','AzureKinectExamples/SDK','AzureKinectExamples/SDK.meta','extOSC.meta','extOSC/Scripts','extOSC/Scripts.meta')
if (!$AssetsSource) {
    # Retrieve just the integration files from the original public project's pinned revision.
    $rev = '9778120a07a629e76af41ed0350183eed2addf16'
    $cache = Join-Path $root '.setup'
    $repo = Join-Path $cache 'dependencies.git'
    $AssetsSource = Join-Path $cache 'Assets'
    if (!(Test-Path "$cache/ready")) {
        git init --bare --quiet $repo
        if ($LASTEXITCODE) { throw 'Git is required.' }
        git -C $repo config remote.origin.url https://github.com/efremx/Boids-Kinect-OSC.git
        git -C $repo config remote.origin.promisor true
        git -C $repo config remote.origin.partialclonefilter blob:none
        git -C $repo fetch --quiet --no-tags --depth=1 --filter=blob:none origin $rev
        if ($LASTEXITCODE) { throw 'Cannot retrieve the dependency revision. Use -AssetsSource for offline setup.' }
        $paths = $vendor | ForEach-Object { "Assets/$_" }
        git -C $repo archive --format=tar "--output=$cache/plugins.tar" $rev -- $paths
        if ($LASTEXITCODE) { throw 'Dependency export failed.' }
        tar.exe -xf "$cache/plugins.tar" -C $cache
        if ($LASTEXITCODE) { throw 'Dependency extraction failed.' }
        Set-Content "$cache/ready" $rev
    }
}
function Restore-StationFile($source,$target) {
    if (Test-Path -LiteralPath $target) { return }
    [void][System.IO.Directory]::CreateDirectory((Split-Path -Parent $target))
    [System.IO.File]::Copy($source,$target,$false)
}
$AssetsSource = (Resolve-Path -LiteralPath $AssetsSource).Path
foreach ($part in $vendor) {
    $path = Join-Path $AssetsSource $part
    foreach ($file in (Get-ChildItem -LiteralPath $path -Recurse -File)) {
        $rel = $file.FullName.Substring($AssetsSource.Length + 1)
        Restore-StationFile $file.FullName (Join-Path "$root/Assets" $rel)
    }
}
foreach ($line in (Get-Content "$PSScriptRoot/Runtime.sha256")) {
    $hash,$name = $line -split '  ',2
    $to = Join-Path $root $name
    $from = Join-Path $SdkTools (Split-Path -Leaf $name)
    if (!(Test-Path $to)) {
        if ((Get-FileHash -LiteralPath $from).Hash -ne $hash) {throw "Unexpected SDK file $from"}
        Restore-StationFile $from $to
    }
    if ((Get-FileHash -LiteralPath $to).Hash -ne $hash) {throw "Check SDK version for $name"}
}
Write-Output 'Unity integrations restored and station runtime hashes verified.'
