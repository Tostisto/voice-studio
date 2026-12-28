# Third-party components

Not legal advice. This repository holds only source. Building or running it brings the parts below from their own
publishers. Check the current licence texts before you give a build to others or sell its output.

## In a build

| Component | Licence |
|---|---|
| sherpa-onnx | Apache-2.0 |
| ONNX Runtime | MIT |
| espeak-ng, linked into sherpa-onnx | **GPL-3.0-or-later** |
| .NET runtime, ASP.NET Core and Aspire | MIT |
| OpenTelemetry .NET | Apache-2.0 |
| Model Context Protocol C# SDK | Apache-2.0 |
| React, wavesurfer.js, Phosphor icons | MIT, Apache-2.0, BSD-3-Clause. A page build writes their texts beside the page |

**Because of espeak-ng, giving a build to others means meeting the GPL**, including offering the source. For private
use this does not arise. See [ADR 0001](docs/adr/0001-piper-phonemizer.md).

## Downloaded by you

| Component | Licence |
|---|---|
| Piper voices | Per voice, see its `MODEL_CARD`. `jirka` is CC0, fine-tuned from a Hi-Fi TTS model (CC BY 4.0, credit required) |
| Supertonic 3 weights | OpenRAIL-M, with use restrictions |
| Training base `jirka` (Czech) | As above. Credit: base model trained on Hi-Fi TTS (reader 92, Cori Samuel), CC BY 4.0, via rhasspy/piper-checkpoints |
| Training base `ljspeech` (English) | Public domain according to its card. Credit: trained by Bryce Beattie on LJ Speech (read by Linda Johnson, LibriVox), via rhasspy/piper-checkpoints |
| Piper training program (piper1-gpl) | **GPL-3.0** |
| MOSS-TTS models | Apache-2.0 |
| faster-whisper and the Whisper large-v3 weights | MIT |
| ffmpeg, if you install it | LGPL or GPL, depending on the build. It runs as a separate program |

A trained voice carries the credit of its base in its `MODEL_CARD`. Keep it when you share the voice.
