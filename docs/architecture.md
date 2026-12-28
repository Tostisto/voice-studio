# Architecture

Clean architecture. Dependencies point inwards and `VoiceStudio.Architecture.Tests` enforces it.

| Project | Holds | May reference |
|---|---|---|
| `Domain` | Audio, speech values, text rules. Pure code. The Czech words are embedded JSON | nothing |
| `Application` | Use cases and ports (`ITtsEngine`) | Domain |
| `Infrastructure` | Voice engines, audio encoding, project storage | Application, Domain |
| `Api`, `Lab.Api` | HTTP endpoints, composition roots. They serve no pages | all of the above |
| `ServiceDefaults` | Telemetry, health checks, agent access and the check that refuses other web sites | nothing |
| `AppHost` | Starts the APIs, the Trainer and the pages with Aspire | Api, Lab.Api (by path), one shared file of Infrastructure |

Inside a project, folders are features (`Speech`, `Projects`, `Cloning`), not kinds of class. A port lives with the
feature that uses it, and namespaces follow folders. The build enforces the namespaces.

## Request flow

`POST /api/speech` -> `SynthesizeSpeechHandler` validates, splits into sentences, reads numbers as words if the voice is
Czech, asks the `ITtsEngine` that owns the voice, joins the clips -> `WavEncoder`.

## Projects

`ProjectService` owns saved scripts. A take stores a fingerprint of voice, speed and spoken text, so
changing any of them marks it stale without extra bookkeeping. `IProjectStore` is implemented as plain
folders (JSON plus WAV). Move to a database only when more than one user needs it.

`VoiceoverJobs` generates a whole project in the background, one at a time, for agents and the plain API.
`BackgroundJobs` is the queue behind it, and the Lab uses the same one.

## Agents

Each API also answers at `/mcp` with a few tools (`Api/Agents`, `Lab.Api/Agents`). They call the same use cases as the
endpoints and hold no rules of their own. `AddAgentAccess` sets the server up. See [mcp.md](mcp.md).

## Any platform

Programs outside .NET are found and run in one place, `CommandLine`: afconvert or ffmpeg for M4A, `tar` for downloads.
`PythonEnvironment` knows where a virtual environment keeps its programs on each system. AppHost compiles the same file.

## Engines

`ITtsEngine` lists voices, the settings each one declares (`VoiceParameter`) and speaks a sentence.

| Engine | Runs | Voices come from |
|---|---|---|
| `SherpaPiperEngine` | in-process (sherpa-onnx) | `models/vits-piper-*`, any language |
| `SherpaSupertonicEngine` | in-process (sherpa-onnx) | the Supertonic model folder |
| `ClonedVoiceEngine` | asks Voice Lab over HTTP on localhost | the lab's saved voices |

A voice has one language. A model that speaks several is listed once per language (`supertonic-3`,
`supertonic-3-en`). `VoiceDownloads` installs the voices listed in `appsettings.json`: it continues a
broken download, checks the SHA-256, unpacks beside the models and moves the folder into place only when it is complete.

## Voice Lab

Cloning is a second API, `VoiceStudio.Lab.Api` (port 5017). It uses the same
layers: `Domain/Cloning` (rules), `Application/Cloning` (use cases, one job at a time) and
`Infrastructure/Cloning` (files and the model). `AddCloning` registers them. The studio does not.

- Voices and takes are JSON and WAV in `trainer/data/private/lab`. Files are changed in place, so
  keys this version does not know survive.
- The MOSS models are Python. `MossModels` runs one worker process at a time, with that model's own
  environment, and speaks to it in lines of JSON. `Lab:Device` chooses its hardware. What it prints goes to the lab's log.
- The studio asks the lab to speak cloned voices over HTTP. The studio works without it.

Recording and fine-tuning are **Voice Trainer**, a Python app in `trainer` (port 5018).

## Planned, not built

An own Czech phonemizer, see [ADR 0001](adr/0001-piper-phonemizer.md).
