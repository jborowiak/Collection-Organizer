# Models

The ONNX model files are git-ignored. Fetch them with:

```bash
tools/get-model.sh        # Linux / macOS / Git Bash / CI
tools/get-model.ps1       # Windows PowerShell
```

Both scripts download the file named in `model.lock` and fail if its SHA-256 differs.

## dinov2-small.onnx

| | |
|---|---|
| Model | DINOv2 ViT-S/14 (`facebook/dinov2-small`), 384-dim |
| License | Apache-2.0 (weights from Meta). The ONNX repo `Xenova/dinov2-small` is a plain format conversion and declares no license of its own |
| Source | `https://huggingface.co/Xenova/dinov2-small` (`onnx/model.onnx`, fp32, 88,459,888 bytes) |
| Version string | `EmbeddingModel.Version` = `dinov2-vits14-onnx-1` (`src/SugarBags.Domain/EmbeddingModel.cs`) |

### Tensors (read with onnxruntime)

| Direction | Name | Shape | Type |
|---|---|---|---|
| Input | `pixel_values` | `[batch, 3, height, width]` (dynamic; height and width must be multiples of 14) | float32 |
| Output | `last_hidden_state` | `[batch, 1 + (H/14)·(W/14), 384]` — for 224×224: `[1, 257, 384]` | float32 |

There is **no pooled output**. Token 0 of `last_hidden_state` is the **CLS token**; tokens 1…256 are the patch tokens.
The final layer norm is already applied (`apply_layernorm: true`).

**Step 5 should use:** `last_hidden_state[0, 0, :]` (CLS, 384 floats), then L2-normalize.

### Preprocessing (from `preprocessor_config.json`)

RGB, resize to 224×224, scale to 0..1, normalize with mean `(0.485, 0.456, 0.406)` and std `(0.229, 0.224, 0.225)`, channel-first (NCHW).
