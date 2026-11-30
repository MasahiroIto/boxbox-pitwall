# Installs the latest public SimHub release into a temp folder so the plugin can be
# compiled against SimHub's own DLLs. Those DLLs are only build-time references:
# they are never copied into the plugin output or the release zip.
param(
    [Parameter(Mandatory = $true)][string]$InstallDir
)
$ErrorActionPreference = 'Stop'

$download = Join-Path $env:RUNNER_TEMP 'simhub-download'
New-Item -ItemType Directory -Force -Path $download | Out-Null

$tag = gh release view --repo SHWotever/SimHub --json tagName --jq .tagName
Write-Host "SimHub release: $tag"
gh release download $tag --repo SHWotever/SimHub --dir $download --pattern '*.zip' --pattern '*.exe'
Get-ChildItem $download | ForEach-Object { Write-Host "  downloaded $($_.Name) ($($_.Length) bytes)" }

Get-ChildItem $download -Filter *.zip | ForEach-Object {
    Expand-Archive -Path $_.FullName -DestinationPath $download -Force
}

$setup = Get-ChildItem $download -Recurse -Filter *.exe | Where-Object { $_.Name -like '*Setup*' } | Select-Object -First 1
if (-not $setup) { throw "No SimHub setup .exe found in the release assets" }
Write-Host "Running $($setup.Name) silently into $InstallDir"

# Inno Setup silent install into our own folder.
$proc = Start-Process -FilePath $setup.FullName -PassThru -ArgumentList @(
    '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-', '/NOICONS', "/DIR=$InstallDir"
)
if (-not $proc.WaitForExit(15 * 60 * 1000)) { throw "SimHub setup did not finish in 15 minutes" }
Write-Host "Setup exit code: $($proc.ExitCode)"

# The installer may start SimHub at the end; we only need its files.
Get-Process -Name 'SimHubWPF' -ErrorAction SilentlyContinue | Stop-Process -Force

foreach ($dll in 'SimHub.Plugins.dll', 'GameReaderCommon.dll', 'SimHub.Logging.dll', 'log4net.dll') {
    if (-not (Test-Path (Join-Path $InstallDir $dll))) { throw "$dll not found in $InstallDir" }
}
"version=$tag" >> $env:GITHUB_OUTPUT
