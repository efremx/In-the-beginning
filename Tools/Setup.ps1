[CmdletBinding()]
param(
    [string]$AssetsSource,
    [string]$SdkTools = (Join-Path $env:ProgramFiles 'Azure Kinect Body Tracking SDK\tools')
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$vendor = @('AzureKinectExamples.meta','AzureKinectExamples/KinectScripts','AzureKinectExamples/KinectScripts.meta','AzureKinectExamples/Resources','AzureKinectExamples/Resources.meta','AzureKinectExamples/SDK','AzureKinectExamples/SDK.meta')
if (!$AssetsSource) { $AssetsSource = Join-Path $root 'Assets' }
if (!(Test-Path -LiteralPath (Join-Path $AssetsSource 'AzureKinectExamples/KinectScripts/KinectManager.cs'))) {
    throw 'Supply an Assets directory containing Azure Kinect Examples. See Documentation/Setup.md.'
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
$scripts = "$root/Assets/AzureKinectExamples/KinectScripts"
if (!(Select-String -LiteralPath "$scripts/KinectManager.cs.meta" -Pattern '6b531f336dfee5f438f94ed501caefc7' -Quiet) -or
    !(Select-String -LiteralPath "$scripts/Interfaces/Kinect4AzureInterface.cs.meta" -Pattern 'e8f864d895d4d9c4cb2a9b96bb86c08b' -Quiet)) {
    throw 'Scene reference mismatch. Check the integration version.'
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
