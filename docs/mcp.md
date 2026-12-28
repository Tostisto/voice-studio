# Voiceovers by an AI agent

Studio and Lab each have an [MCP](https://modelcontextprotocol.io) address, so an agent can use them while they run.
They answer only on this computer and need no key.

| Server | Address | For |
|---|---|---|
| Voice Studio | `http://localhost:5016/mcp` | Whole voiceovers, cloned voices included |
| Voice Lab | `http://localhost:5017/mcp` | Trying takes of a cloned voice |

For voiceovers the Studio is enough.

## Connect

Claude Code:

```sh
claude mcp add --transport http voice-studio http://localhost:5016/mcp
claude mcp add --transport http voice-lab http://localhost:5017/mcp
```

Other agents that run on this computer need a server of the type "Streamable HTTP" with the same address.

Connectors added by address in claude.ai or Claude Desktop connect from the internet, so they cannot reach these
servers. Do not open the servers to the internet with a tunnel: they have no login.

Then ask, for example:

> Make a Czech voiceover of this text with the voice supertonic-3 and give me the link to the audio.

> Show me how this text will be read, and respell the words that sound wrong.

> Try my cloned voice anna on this sentence, five takes.

## Tools

| Studio | Does |
|---|---|
| `list_voices` | Voices of one language, with licence and credit |
| `preview_text` | Shows how numbers, dates and abbreviations will be read |
| `create_voiceover` | Saves a text as a project and starts generating it |
| `get_voiceover` | Waits up to 20 seconds, then gives the state and, when ready, links to WAV and SRT |
| `list_sentences` | Sentences with their ids, 50 at a time |
| `generate_voiceover` | Continues after a failure or a restart |
| `update_sentence` | Changes the text or voice of one sentence and generates it again |

| Lab | Does |
|---|---|
| `list_cloned_voices` | Cloned voices, models and languages |
| `start_takes` | Reads a short text with a cloned voice, 1 to 8 times |
| `get_takes` | Waits up to 20 seconds, then gives the progress and links to the finished takes |

A voiceover made by an agent appears in the Studio history, where you can edit it.

## Left to a person

An agent cannot add a cloned voice, because the speaker must agree. It cannot rate takes, because a rating changes the
voice and somebody must listen. It cannot delete anything.

## Privacy

Text and audio stay on this computer. The agent itself may send what it reads to its own provider.

## Without MCP

The same work through the plain API:

```sh
curl -X POST localhost:5016/api/projects -H 'Content-Type: application/json' \
  -d '{"name":"Hello","text":"Dobrý den.","voice":"supertonic-3"}'      # returns the id
curl -X POST localhost:5016/api/projects/ID/takes                      # starts generating
curl localhost:5016/api/projects/ID/progress                           # state and links
```

Both servers describe their API at `/openapi/v1.json`.
