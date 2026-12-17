#!/bin/bash
# Run from the repository root. Keep this instance separate from the desktop app.
set -eu
cd "$(dirname "$0")"
base="../../../.artifacts/experiments/$(basename "$PWD")"
mkdir -p "$base/models/OCRia-1-BF16"
cd "$base"
model=models/OCRia-1-BF16
revision=489f5fa8f63858545368b9aff44256bbea6e46bc
for file in LICENSE prompt.txt chat_template.jinja config.json generation_config.json processor_config.json tokenizer.json tokenizer_config.json model.safetensors; do
    if [ ! -f "$model/$file" ]; then
        curl -fLsS --retry 3 -C - "https://huggingface.co/llamaindex/OCRia-1/resolve/$revision/$file" -o "$model/$file.part"
        mv "$model/$file.part" "$model/$file"
    fi
done
echo "426d9aa2df62e72e1e79068698962b407208d45df06b612641a87fc50f904a87  $model/model.safetensors" | shasum -a 256 -c -
exec omlx serve --host 127.0.0.1 --port 18086 --model-dir "$PWD/models" --base-path "$PWD/server" \
    --no-hf-cache --no-cache --max-image-side-length 5120 --max-image-upload-size 48MB --headless
