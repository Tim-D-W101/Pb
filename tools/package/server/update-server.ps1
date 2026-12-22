# Brings this Pb dedicated server up to date (Server.bat runs it before each start) with the release it belongs to
# (channel.txt): "test-build", the newest finished build, or "preview-<number>", a try-out of something not finished
# yet, which goes back to the finished game once the preview is over (its release is gone). When the release's version
# differs from this one's (version.txt), it downloads Pb-server-windows.zip and puts its files in place of these,
# keeping your server.jsonc. Any problem (offline, GitHub down) just starts the version you have.
# Players' copies update with Play.bat, and a server only lets in copies of its own version, so start the server
# again after a new build (docs/hosting.md).
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'  # the progress bar makes downloads several times slower
# GitHub needs TLS 1.2, which Windows PowerShell 5.1 doesn't always offer by default.
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
# (PB_RELEASES_URL points it at a stand-in, for tools/ci/update-channel-test.sh.)
$releases = if ($env:PB_RELEASES_URL) { $env:PB_RELEASES_URL } else { 'https://github.com/Tim-D-W101/Pb/releases/download' }
$finished = 'test-build'
$here = $PSScriptRoot

# Downloads a release's manifest. False if there's no such release any more (GitHub answers 404); any other trouble throws.
# A release being replaced is without its manifest for a second or two, so it's looked for twice.
function Get-Manifest([string] $url, [string] $to) {
    foreach ($again in $true, $false) {
        try {
            Invoke-WebRequest "$url/manifest.txt" -OutFile $to -UseBasicParsing -TimeoutSec 15
            return $true
        } catch {
            if ([int]$_.Exception.Response.StatusCode -ne 404) { throw }
            if ($again) { Start-Sleep -Seconds 5 }
        }
    }
    return $false
}

try {
    # Saved to a file and read back: GitHub serves it as binary, which older PowerShell won't hand back as text.
    $manifest = Join-Path $env:TEMP 'Pb-server-manifest.txt'
    $channelFile = Join-Path $here 'channel.txt'
    $channel = if (Test-Path $channelFile) { (Get-Content $channelFile -TotalCount 1).Trim() } else { $finished }
    if ($channel -notmatch '^preview-\d+$') { $channel = $finished }
    if (-not (Get-Manifest "$releases/$channel" $manifest)) {
        if ($channel -eq $finished) { throw 'there is no build to download' }
        Write-Host 'This preview is over: going back to the finished game.'
        $channel = $finished
        if (-not (Get-Manifest "$releases/$channel" $manifest)) { throw 'there is no build to download' }
        Set-Content $channelFile $finished
    }
    $base = "$releases/$channel"
    $newest = ''
    foreach ($line in (Get-Content $manifest)) {
        if ($line -match '^\s*version\s*=\s*(.+?)\s*$') { $newest = $Matches[1]; break }
    }
    if (-not $newest) { throw 'the release names no version' }
    $versionFile = Join-Path $here 'version.txt'
    $have = if (Test-Path $versionFile) { (Get-Content $versionFile -TotalCount 1).Trim() } else { 'none' }
    if ($newest -eq $have) {
        Write-Host "This Pb server ($have) is the newest."
    } else {
        Write-Host "Updating the Pb server from $have to $newest..."
        $zip = Join-Path $env:TEMP "Pb-server-$newest.zip"
        $unpacked = Join-Path $env:TEMP "Pb-server-$newest"
        Invoke-WebRequest "$base/Pb-server-windows.zip" -OutFile $zip -UseBasicParsing
        if (Test-Path $unpacked) { Remove-Item $unpacked -Recurse -Force }
        Expand-Archive $zip -DestinationPath $unpacked -Force
        # Everything but your settings.
        robocopy (Join-Path $unpacked 'Pb-server') $here /E /XF server.jsonc /R:2 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
        if ($LASTEXITCODE -ge 8) { throw "couldn't copy the new files in (is the server still running?)" }
        Remove-Item $zip, $unpacked -Recurse -Force -ErrorAction SilentlyContinue
        Write-Host "Updated to $((Get-Content $versionFile -TotalCount 1).Trim())."
    }
} catch {
    Write-Host "Couldn't update ($($_.Exception.Message)). Starting the version you have."
    Start-Sleep -Seconds 3
}
