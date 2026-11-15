#!/usr/bin/env bash
# Downloads the DINOv2 ViT-S/14 ONNX model into models/ and verifies its SHA-256
# against models/model.lock. Fails if the checksum differs. Idempotent.
#
# Source: Xenova/dinov2-small on Hugging Face (plain ONNX export of
# facebook/dinov2-small, Apache-2.0 weights; the Xenova repo declares no license
# of its own). See models/README.md.
#
# Fallback (if the download source disappears): export it yourself with Python,
#   pip install "optimum[exporters]" torch
#   optimum-cli export onnx --model facebook/dinov2-small --task feature-extraction out/
#   cp out/model.onnx models/dinov2-small.onnx
# An own export has a different checksum: update SHA256 in models/model.lock
# (and bump EmbeddingModel.Version, because the vectors will differ slightly).
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
lock="$root/models/model.lock"

get() { grep -E "^$1=" "$lock" | head -n1 | cut -d= -f2- | tr -d '\r'; }
file="$(get FILE)"; url="$(get URL)"; expected="$(get SHA256)"
target="$root/models/$file"

sha() {
  if command -v sha256sum >/dev/null 2>&1; then sha256sum "$1" | cut -d' ' -f1
  else shasum -a 256 "$1" | cut -d' ' -f1; fi
}

if [[ -f "$target" && "$(sha "$target")" == "$expected" ]]; then
  echo "Model already present and verified: $target"
  exit 0
fi

echo "Downloading $url"
tmp="$target.download"
curl -fL --retry 3 -o "$tmp" "$url"

actual="$(sha "$tmp")"
if [[ "$actual" != "$expected" ]]; then
  rm -f "$tmp"
  echo "ERROR: checksum mismatch for $file" >&2
  echo "  expected $expected" >&2
  echo "  actual   $actual" >&2
  exit 1
fi

mv -f "$tmp" "$target"
echo "Model ready and verified: $target"
