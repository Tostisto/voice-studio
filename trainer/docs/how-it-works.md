# How it works

There are two ways to get a voice. Both need the speaker's consent.

| | Cloning (Voice Lab) | Training (Voice Trainer) |
|---|---|---|
| You provide | 10 to 30 seconds of speech | recorded sentences, ideally 1 to 3 hours |
| Takes | minutes | hours to days |
| What is trained | nothing | a copy of a Czech or English Piper voice |
| Result | recordings made by a large model | a small voice file, about 32 MB |
| Runs on | a computer with the large model | anything that runs Piper voices |

## Cloning

```mermaid
flowchart LR
    sample[Voice sample] --> round[Generate takes]
    text[Your text] --> round
    round --> listen[Listen and rate]
    listen -- "more like the good ones" --> round
    listen --> wav[Download]
```

The model (MOSS-TTS) already knows how to speak. It listens to the sample each time and reads your text in
that voice. **Ratings do not train it.** Each take has its own random seed, temperature and `top_p`. The next
round stays close to the settings of the takes you liked, and one take tries something different.

## Training

```mermaid
flowchart LR
    record[Recordings with text] --> train[Train]
    base[Base voice of the language] --> train
    train --> snapshot[Snapshot]
    snapshot -- "not there yet" --> train
    snapshot --> install[Install in the Studio]
    install --> export[Download]
```

1. **Record or upload.** Whisper cuts long recordings into pieces of 1 to 15 seconds and writes down the words.
   You correct them and keep the good ones. Nothing is trained on until you keep it. Bad takes are marked.
2. **Train.** It starts from the stock voice of its language, `jirka` for Czech and `ljspeech` for English, so it only
   learns how the speaker differs. Ten sentences are enough to try it, not to sound good.
3. **Listen.** A snapshot reads six test sentences with the newest checkpoint. It does not train further.
   Compare snapshots blind. Later is not always better.
4. **Use.** Install a snapshot in the Studio, set its intonation, rhythm and pronunciations, or download it:
   a complete package for other programs, or a `.voice` file for another Voice Studio.

### Settings

| Setting | What it does |
|---|---|
| Starts from | the stock voice of the language, or another voice of yours that speaks it. Fixed after the first start |
| Length | how many times training goes through all recordings (epochs) |
| Learning | careful stays closer to the starting voice. Use it with little data |
| Model size | small is about 32 MB, full precision about 63 MB |
| Snapshots | how often one is made by itself, while the page is open |

The exact numbers are under **Advanced**. Lower **Sentences at once** if memory runs out. Changing the length or the
learning of a trained voice starts a new stage: it keeps what it has learned.

Training uses the GPU of a Mac or an NVIDIA card. The Neural Engine cannot train, and the CPU is many times slower.
We have only trained on a Mac.

## Limits

- English training has had one test run of ten epochs, on a synthetic voice.
- Training has had only short runs on real speech, so the quality to expect is unknown.
- Uploads are not checked for a second speaker or music.
- Cloned voices cannot be exported: they need the large model wherever they run.
- espeak-ng data in a complete package is GPL-3.0. Read the voice's `MODEL_CARD` before sharing it.

The code of all three apps is described in [the architecture](../../docs/architecture.md).
