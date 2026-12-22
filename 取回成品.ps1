# 从 GitHub Release 取回 Quiddre Shield 最新版 exe 到本脚本所在目录
# 用法：右键 → 使用 PowerShell 运行；或  powershell -ExecutionPolicy Bypass -File .\取回成品.ps1
# 不需要令牌：仓库是公开的，走 api.github.com 匿名下载（github.com 网页在本机不通，api 通）

$ErrorActionPreference = 'Stop'
$repo = 'lzm-Python/quiddre-shield'
$outDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$hdr = @{ 'User-Agent' = 'quiddre-shield'; 'Accept' = 'application/vnd.github+json' }

Write-Host "查询最新版本..."
$rel = Invoke-RestMethod "https://api.github.com/repos/$repo/releases/latest" -Headers $hdr -TimeoutSec 30
$asset = $rel.assets | Where-Object { $_.name -like '*.exe' } | Select-Object -First 1
if (-not $asset) { throw "最新版本 $($rel.tag_name) 里没有 exe 附件" }

Write-Host ("找到 " + $rel.tag_name + "  →  " + $asset.name + "  " + $asset.size + " 字节")

$tmp = Join-Path $outDir 'Quiddre Shield.exe'
$part = $tmp + '.part'
if (Test-Path $part) { Remove-Item $part -Force }
& curl.exe -sS -L -H "Accept: application/octet-stream" -o $part "https://api.github.com/repos/$repo/releases/assets/$($asset.id)"
if (-not (Test-Path $part)) { throw '下载失败' }

$bytes = (Get-Item $part).Length
if ($bytes -ne $asset.size) { Remove-Item $part -Force; throw "大小不符：下载 $bytes，远端 $($asset.size)" }

Move-Item -LiteralPath $part -Destination $tmp -Force
$sha = (Get-FileHash -LiteralPath $tmp -Algorithm SHA256).Hash.ToLower()
Write-Host ("已取回：Quiddre Shield.exe   " + $bytes + " 字节")
Write-Host ("SHA256： " + $sha)
Write-Host ("版本： " + $rel.tag_name)
