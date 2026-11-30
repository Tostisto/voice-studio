# Code style

`.editorconfig` and `Directory.Build.props` are the source of truth. The build enforces them, except unused
`using` lines, which `./scripts/check.sh` finds.

- File-scoped namespaces, braces always, one public type per file.
- `_camelCase` private fields, `PascalCase` constants and static readonly fields.
- Nullable enabled. Records for data. `sealed` unless designed for inheritance.
- Expected failures are return values (`SpeechError`, `ProjectError`). Cloning uses `CloningException`. Other exceptions are for bugs and infrastructure faults.
- Async all the way, with a `CancellationToken` as the last parameter.
- No comments and no XML docs: names and tests explain the code. Reasons for a decision go into `docs/`, reasons
  for a suppressed rule into `.editorconfig` or `web/.oxlintrc.json`.
- Namespaces follow folders. Words, addresses, limits people may want to change and catalogues are data (JSON), not code.
- `web/.oxlintrc.json` and `web/.prettierrc.json` hold the style of the pages. Run `npm run lint` and `npm run format` in
  `web/`. Both gates check them. CSS is formatted by hand, one rule per line.
- Texts people read (pages, messages, docs) use short sentences: no long dashes and no semicolons.
- Tests: xUnit v3, names as sentences with underscores, no mocking library (small fakes).
- `VOICE_STUDIO_REAL_VOICES=1 dotnet test --project tests/VoiceStudio.Api.Tests` also downloads two real voices (up to
  130 MB each), speaks with them and exports WAV and M4A. M4A needs afconvert or `ffmpeg`.
