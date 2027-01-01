#!/usr/bin/env bash
# Fetches what a device needs to write down a told recipe by itself (docs/features/family-voices.md):
# the browser library and the speech model, both pinned by checksum, about 270 MB.
#   scripts/fetch-speech.sh <target folder>      then set Daolicious__SpeechPath to that folder
# The image build runs it (Dockerfile); without the files the app offers typing only.
# To update: change versions and checksums and raise "version", the address the devices keep them under.
set -euo pipefail
version=1
target=${1:?target folder}/$version

transformers=4.3.2                               # Apache-2.0
onnxruntime=1.31.0-dev.20260914-8d85527a0        # MIT, the version transformers.js asks for
model=36050c46d777d46dc4b5f43f6d90574fc38f8732   # onnx-community/whisper-small, OpenAI Whisper, Apache-2.0

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
get() { curl --fail --silent --show-error --location --retry 5 --retry-all-errors --output "$2" "$1"; }

mkdir -p "$target/whisper-small/onnx"
get "https://registry.npmjs.org/@huggingface/transformers/-/transformers-$transformers.tgz" "$work/transformers.tgz"
get "https://registry.npmjs.org/onnxruntime-web/-/onnxruntime-web-$onnxruntime.tgz" "$work/onnxruntime.tgz"
tar -xzf "$work/transformers.tgz" -C "$target" --strip-components=2 package/dist/transformers.min.js
tar -xzf "$work/onnxruntime.tgz" -C "$target" --strip-components=2 \
  package/dist/ort-wasm-simd-threaded.mjs package/dist/ort-wasm-simd-threaded.wasm
for file in config.json generation_config.json preprocessor_config.json tokenizer.json tokenizer_config.json \
  onnx/encoder_model_quantized.onnx onnx/decoder_model_merged_quantized.onnx; do
  get "https://huggingface.co/onnx-community/whisper-small/resolve/$model/$file" "$target/whisper-small/$file"
done

(cd "$target" && sha256sum --check --quiet --strict) <<'SUMS'
c57ca56328877353a575e51bbca6f18450027d6c9bf2307a2cb2c41363b4de9f  ort-wasm-simd-threaded.mjs
06ba057753da3847e4c24f02d91ab133455b0817c69a44993a9a53a2146df9e3  ort-wasm-simd-threaded.wasm
8b5a3171f8876bab2b1820a7d65eb87628e3d30bb5ea85b9dd398e76eb34decb  transformers.min.js
457854d452f17661e197d74aee12b8e74fb75ba30ebfaa7426d0d61ea1e08a18  whisper-small/config.json
f538b28220c6a6d6f1af1458d4141cacb4ef4963df3de98a19490440c412ddf0  whisper-small/generation_config.json
ec07c3cbb64172c39791e26ee870a65ac22b458c36722bfe2776b3dbf741e0c9  whisper-small/onnx/decoder_model_merged_quantized.onnx
a43a83f3c5361cd591cfa7c36f14b43cf7cb22f47a415cc14a8d557be800fa92  whisper-small/onnx/encoder_model_quantized.onnx
a6a76d28c93edb273669eb9e0b0636a2bddbb1272c3261e47b7ca6dfdbac1b8d  whisper-small/preprocessor_config.json
27fc476bfe7f17299480be2273fc0608e4d5a99aba2ab5dec5374b4482d1a566  whisper-small/tokenizer.json
2a4c4281cf9f51ac6ccc406fdc711a087afe6530f671fa7b80953edc498275ce  whisper-small/tokenizer_config.json
SUMS
