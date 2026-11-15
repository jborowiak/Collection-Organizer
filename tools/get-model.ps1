<#
Downloads the DINOv2 ViT-S/14 ONNX model into models/ and verifies its SHA-256
against models/model.lock. Fails if the checksum differs. Idempotent.

Source: Xenova/dinov2-small on Hugging Face (plain ONNX export of
facebook/dinov2-small, Apache-2.0 weights; the Xenova repo declares no license
of its own). See models/README.md.

Fallback (if the download source disappears): export it yourself with Python,
  pip install "optimum[exporters]" torch
  optimum-cli export onnx --model facebook/dinov2-small --task feature-extraction out/
  Copy-Item out/model.onnx models/dinov2-small.onnx
An own export has a different checksum: update SHA256 in models/model.lock
(and bump EmbeddingModel.Version, because the vectors will differ slightly).
#>
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$root = Split-Path -Parent $PSScriptRoot
$lock = @{}
Get-Content (Join-Path $root 'models/model.lock') |
    Where-Object { $_ -match '^[A-Z0-9_]+=' } |
    ForEach-Object { $k, $v = $_ -split '=', 2; $lock[$k] = $v.Trim() }

$target = Join-Path $root "models/$($lock.FILE)"
$expected = $lock.SHA256

if ((Test-Path $target) -and ((Get-FileHash $target -Algorithm SHA256).Hash -eq $expected)) {
    Write-Host "Model already present and verified: $target"
    exit 0
}

Write-Host "Downloading $($lock.URL)"
$tmp = "$target.download"
Invoke-WebRequest -Uri $lock.URL -OutFile $tmp

$actual = (Get-FileHash $tmp -Algorithm SHA256).Hash
if ($actual -ne $expected) {
    Remove-Item $tmp -Force
    Write-Error "Checksum mismatch for $($lock.FILE)`n  expected $expected`n  actual   $actual"
    exit 1
}

Move-Item $tmp $target -Force
Write-Host "Model ready and verified: $target"
