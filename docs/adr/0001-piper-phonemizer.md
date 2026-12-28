# 0001: Stay on sherpa-onnx 1.x for now

Date: 2026-12-24. Status: accepted for development only.

## Context

sherpa-onnx 2.0 ignores the espeak-ng data folder and expects phoneme codepoints from an external
phonemizer. With 2.0.4 the Czech Piper voice failed: "Failed to convert ... to token IDs".
1.13.8 phonemizes internally with espeak-ng, which is GPL-3.0.

## Decision

Pin 1.13.8 so development can continue. **Do not ship this in a distributed app** without a licence
review.

## Way out

Write a Czech grapheme-to-phoneme converter in `Domain` that produces the codepoints the voice was
trained on, pass them to sherpa-onnx 2.x, and use espeak-ng output only as a test reference.
