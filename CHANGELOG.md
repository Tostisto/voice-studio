# Changelog

## 0.1.0

First version of the voiceover generator.

- Voices in Czech, English and other languages, some downloaded from the page: Piper and ten Supertonic presets. Cloned voices appear when Voice Lab runs.
- Scripts kept in a list with their sentences: edit, reorder, regenerate, a voice per sentence.
- Voice settings, speed, pause, pronunciation list.
- Czech reading of numbers, dates, times, units and abbreviations, in the case the preposition asks for.
- Text and subtitle import, and WAV, M4A and SRT export.
- Voice Lab: cloning a voice in rated rounds of takes.
- Voice Trainer, in `trainer/`: recording a speaker and fine-tuning a Czech or English Piper voice.
- A separate web page for each app, with one shared look. The APIs serve only data, with a description of the API at `/openapi/v1.json`.
- Settings for the graphics card and the audio program, so it does not depend on macOS tools.
- Tools for AI agents (MCP) in Studio and Lab, and generating a whole project with one request.

Known limits: an amount whose grammatical case is unclear stays in digits or is read in the basic form. The whole app is
tested only on macOS with Apple Silicon.
