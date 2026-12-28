# Voice Studio

Voiceovers made on your own computer. Built for Czech, and usable in English and other languages.
Nothing is sent to a cloud service.

![Voice Studio: a script edited sentence by sentence](docs/studio.png)

- **Voice Studio** turns a script into a voiceover: pick a voice, change any sentence, download WAV, M4A or subtitles.
- **Voice Lab** clones a voice from a short recording.
- **Voice Trainer** trains a small voice model, about 32 MB, from an hour or more of recordings.

## Start

You need the .NET 10 SDK, the Aspire CLI 17 and Node 22.12 or newer.

```sh
./scripts/start.sh   # Ctrl+C stops everything
```

Open Voice Studio and click the voice to download one: the ten Supertonic voices (129 MB, 31 languages) or a
Piper voice such as Jirka (64 MB, Czech).

| App | Address |
|---|---|
| Voice Studio | http://localhost:5026 |
| Voice Lab | http://localhost:5027 |
| Voice Trainer | http://localhost:5028 |

The Lab and the Trainer also need Python models. [trainer/README.md](trainer/README.md) sets them up.
The Studio works without them.

| System | State |
|---|---|
| macOS, Apple Silicon | Tested. This is where we use it |
| Linux | Only the .NET tests have run, on arm64. Needs `bzip2` for voice downloads and `ffmpeg` for M4A |
| Windows | Not tested. The Studio needs `ffmpeg` for M4A. The Lab and the Trainer need WSL |

[Settings](docs/usage.md#settings) choose the graphics card and the audio program.

## Clone a voice

Add a short recording, write a text and rate the takes. The next takes follow the ones you liked.

![Voice Lab: takes of a cloned voice](docs/lab.png)

## Train a voice

Read sentences aloud or upload recordings, start the training and listen to snapshots on the way.
Training works in Czech and English. [How it works](trainer/docs/how-it-works.md)

![Voice Trainer: sentences and their recordings](docs/trainer.png)

## Learn more

- [Using Voice Studio](docs/usage.md): languages, Czech reading rules, voices, settings
- [Use it from an AI agent](docs/mcp.md): MCP and the plain API
- [Architecture](docs/architecture.md) and [code style](docs/code-style.md)
- [Design rules](web/DESIGN.md) of the pages

| Folder | Contents |
|---|---|
| `src/`, `tests/` | Studio, Lab and Aspire (.NET) |
| `web/` | The three pages (React) |
| `trainer/` | Voice Trainer and the cloning models (Python) |

## Use it fairly

Clone or train a voice only with the speaker's consent, and tell listeners the voice is synthetic.

The source is [MIT](LICENSE). Models and voices keep their own licences, and a build links espeak-ng (GPL-3.0).
Read [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) before you give a build to anyone.
