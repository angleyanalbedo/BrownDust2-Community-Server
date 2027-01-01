# Run as Administrator
# Add or remove hosts file entries

param(
    [switch]$Remove,
    [string]$BindIp = "127.0.0.1"
)

$hostsFile = "$env:SystemRoot\System32\drivers\etc\hosts"
$marker = "# Bd2.PrivateServer"
$entries = @(
    "$BindIp  mt.bd2.pmang.cloud $marker"
    "$BindIp  loki.bd2.pmang.cloud $marker"
    "$BindIp  acf.neonapi.com $marker"
    "$BindIp  global.neonapi.com $marker"
    "$BindIp  global.neowizplay.com $marker"
    "$BindIp  acf.neowizplay.com $marker"
)

$content = Get-Content $hostsFile -Raw -ErrorAction SilentlyContinue
if ($null -eq $content) { $content = "" }
$trimmed = $content -replace '(\r?\n)+$', ''
$lines = if ([string]::IsNullOrEmpty($trimmed)) { @() } else { $trimmed -split "`r?`n" | Where-Object { $_ -notmatch [regex]::Escape($marker) } }

if ($Remove) {
    $lines | Set-Content $hostsFile -Encoding ASCII
    Write-Host "hosts restored (removed Bd2 entries)" -ForegroundColor Green
} else {
    $lines += $entries
    $lines | Set-Content $hostsFile -Encoding ASCII
    Write-Host "hosts entries added ($BindIp):" -ForegroundColor Green
    Write-Host "  $BindIp  mt.bd2.pmang.cloud"
    Write-Host "  $BindIp  loki.bd2.pmang.cloud"
    Write-Host "  $BindIp  acf.neonapi.com"
    Write-Host "  $BindIp  global.neonapi.com"
    Write-Host "  $BindIp  global.neowizplay.com"
    Write-Host "  $BindIp  acf.neowizplay.com"
}

# Flush DNS cache
ipconfig /flushdns | Out-Null
Write-Host "DNS cache flushed" -ForegroundColor Cyan

Write-Host ""
Write-Host "Usage:" -ForegroundColor Cyan
Write-Host "  Add:    .\hosts.ps1 [-BindIp 127.0.0.1]"
Write-Host "  Remove: .\hosts.ps1 -Remove"
