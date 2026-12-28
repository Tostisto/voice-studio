# Using Voice Studio

## Make a voiceover

- Type or paste text, or open a `.txt` or `.srt` file.
- **Generate** the whole text at once, or **Edit sentence by sentence**: each one can be changed, moved,
  generated again and given its own voice, in the menu beside it.
- Choose the voice and speed. Pauses, voice settings and pronunciations are under **More settings**.
- **Make the voiceover**, then download WAV, M4A or SRT subtitles.
- Tell listeners the voice is machine-generated. The Supertonic licence requires it.

Projects (script, settings and audio takes) are folders of JSON and WAV in `data/projects/`.

## How Czech is read

Dates, times, decimals, numbers, ranges, common units and abbreviations are read as words. The preposition decides the
grammatical case:

| Written | Read |
|---|---|
| do 5 km | do pěti kilometrů |
| k 5 % | k pěti procentům |
| s 250 Kč | se dvěma sty padesáti korunami |
| při 300 Kč | při třech stech korunách |
| před 5 lety | před pěti lety |
| mezi 5 a 10 % | mezi pěti a deseti procenty |

When the case or the form is not certain, the text stays as written or is read in the basic form. These stay in digits:

- amounts after *se*, *v* and *po*, such as "vybralo se 500 Kč"
- amounts ending in 1 from 21 up, such as "do 21 km" and "s 21 kg"
- some hours, such as "k 5 h", "v 2 h" and "před 18:00"
- decimals such as "s 2,05 %"
- amounts that describe the next word, such as "s 5 % úrokem", "s 50% slevou" and "k 5 m dlouhému lanu"
- ranges from 1 before a written noun, such as "během 1-2 hodin"
- amounts after *místo*, and after *proti* that follows a comma

Write those as words, or add them to the pronunciation list. The preview shows what will be read. When an update reads a
sentence differently, its saved take is marked as out of date.

Text in other languages goes to the model as it is.

## Voices and languages

A voice belongs to a language. Choose both in the voice dialog. Under **More to download** are the ten Supertonic
voices in 31 languages and Piper voices in English, Czech, Slovak and German, each
with its size and licence. Cloned and trained voices speak Czech or English.

A voice installed from the Trainer appears by itself. A `.voice` file from another computer:

```sh
./scripts/import-voice.sh my-voice-1.voice   # needs bash, unzip, Node and one installed Piper voice
```

It brings its name, version, settings and pronunciations. WAV files that Studio writes are labelled as
synthetic speech inside the file.

## Settings

`src/VoiceStudio.Api/appsettings.json` holds the model folders, threads and quality steps, the languages offered, time
limits and the list of downloadable voices. Add a voice by giving its Piper id, licence and SHA-256.
Voice Lab has its own in `src/VoiceStudio.Lab.Api/`. Any setting there can also be an environment variable, for example
`Lab__Device`.

| What | Setting | Values |
|---|---|---|
| Hardware for cloning | `Lab:Device` | `auto`, `mps` (Mac), `cuda` (NVIDIA), `cpu` |
| Hardware for training and Whisper | `VOICE_DEVICE`, an environment variable | the same |
| Audio program for M4A | `Audio:Encoder` in the Studio | `auto`, `ffmpeg`, `afconvert` or a full path to one of them |
| Audio program for the Trainer | `VOICE_AUDIO_CONVERTER`, an environment variable | `afconvert` or `ffmpeg`. The first one found if not set |
| Trainer folder, with its Python environments | `Lab:Home` | a folder |

The automatic choice takes afconvert, which is part of macOS, and `ffmpeg` elsewhere. WAV needs neither.
The Python interpreter has no setting: every model has its own environment under the Trainer folder. AppHost always starts
the Trainer from `trainer/`.

The Czech words behind numbers, dates, units and abbreviations are data:
`src/VoiceStudio.Domain/Text/Czech/czech.json`.

## Linux and Windows

Not tested as a whole, see the [README](../README.md#start).

- Voice downloads unpack with `tar`, which needs `bzip2` on Linux. M4A needs `ffmpeg`.
- `scripts/start.sh` needs bash. Without it, run `npm ci --ignore-scripts` once in `web/`, then
  `dotnet run --project src/VoiceStudio.AppHost --launch-profile https`.
- Cloning models and training are set up by bash scripts. On Windows, run everything in WSL.

## API

The API describes itself at `/openapi/v1.json`.

| Endpoint | Purpose |
|---|---|
| `GET /api/voices` | Installed voices |
| `GET /api/downloads`, `POST /api/downloads/{id}` | Voices that can be installed |
| `POST /api/text/normalize` | Preview what will be read aloud |
| `POST /api/speech` | WAV audio |
| `POST /api/projects/{id}/takes`, `GET /api/projects/{id}/progress` | Generate a whole project and follow it |
| `/api/projects` | Saved projects, takes, joined audio and SRT (see `ProjectEndpoints.cs`) |

AI agents can use the same features: see [mcp.md](mcp.md).

The API answers only requests addressed to this computer (`localhost`, `127.0.0.1`, `[::1]`).
Piper voices rely on espeak-ng (GPL-3.0), see [ADR 0001](adr/0001-piper-phonemizer.md).
