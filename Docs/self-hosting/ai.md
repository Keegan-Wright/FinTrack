# AI

AI is only in the image's tags ending in `-ai`, e.g. `v0.5.0-ai`. The plain tags have no AI code at all. There are two
ways to use it, and you can turn on either or both:

- **Chat** answers questions about your money in FinTrack, using a model that runs on your own server through
  [Ollama](https://ollama.com). Nothing is sent to an outside AI provider.
- **AI clients (MCP)** lets people connect an AI client they already use. It needs no Ollama. What a client reads goes
  to whichever model it uses.

Each user turns AI on for themselves, and it only ever reads their data.

## Turning on AI clients

1. Uncomment `AI_ENABLED` and `MCP_ENABLED` in the compose file.
2. In `.env`, add `-ai` to the version you run and turn them on, e.g.:

   ```
   FINTRACK_VERSION=v0.5.0-ai
   AI_ENABLED=true
   MCP_ENABLED=true
   ```

3. Start it with `docker compose up -d`.
4. Each user turns on **Use AI** on **Your profile**, which shows how to connect. See
   [Using FinTrack from AI clients](../using/ai-clients.md).

## Turning on chat

1. Run Ollama where FinTrack can reach it. To run it beside FinTrack, add this to the compose file:

   ```yaml
   services:
     ollama:
       image: "docker.io/ollama/ollama:latest"
       volumes:
         - "ollama-models:/root/.ollama"
       networks:
         - "fintrack"
       restart: "unless-stopped"

   volumes:
     ollama-models:
   ```

   Don't publish its port. Ollama has no sign in, so anyone who can reach it can use it.

2. Uncomment `AI_ENABLED`, `CHAT_ENABLED` and `OLLAMA_ENDPOINT` in the compose file.
3. In `.env`, add `-ai` to the version you run, turn them on and set the endpoint, e.g.:

   ```
   FINTRACK_VERSION=v0.5.0-ai
   AI_ENABLED=true
   CHAT_ENABLED=true
   OLLAMA_ENDPOINT=http://ollama:11434
   ```

4. Start it, then pull a model:

   ```sh
   docker compose up -d
   docker compose exec ollama ollama pull qwen3.5:9b
   ```

5. In FinTrack, open **AI** under **Admin settings** in the menu and tick the models people can use. None are allowed
   until you do.
6. Each user turns on **Use AI** on **Your profile**.

![Choosing the models people can use](../images/ai-settings-desktop.png)

## Using a GPU

Models run on the CPU unless Ollama has a GPU, which is usually too slow to be useful. For an NVIDIA card, install the
NVIDIA Container Toolkit and add this to the `ollama` service:

```yaml
deploy:
  resources:
    reservations:
      devices:
        - driver: "nvidia"
          count: "all"
          capabilities: [ "gpu" ]
```

For an AMD card, see [Ollama's Docker guide](https://docs.ollama.com/docker). On Windows with an AMD card, or on a Mac,
install Ollama itself rather than its container, which can't use the GPU there.

## Choosing a model

Only models that can call tools can be ticked, as that's how they read your data. The AI settings page says which can't.

Start with `qwen3.5:9b`, or `qwen3.5:4b` on a smaller GPU. Compared on 38 questions asked three times each, on a desktop
GPU (December 2026):

| Model | Thinking | Right | Usual answer | GPU memory |
|---|---|---|---|---|
| `qwen3.5:9b` | On | 96% | 5 seconds | 6 GB |
| `qwen3.5:4b` | On | 96% | 4 seconds | 4 GB |
| `qwen3:4b` | Always | 97% | 13 seconds | |
| `qwen3.5:4b` | Off | 91% | 1 second | 4 GB |
| `qwen3.5:9b` | Off | 84% | 1 second | 6 GB |
| `granite4.2:3b` | Off | 77% | 1 second | 4 GB |

The top three are too close to tell apart. Both `qwen3.5` models can see images too, so they also read the text of
receipts that are photos, see [Text from receipts](../using/documents.md#text-from-receipts). The questions are about made up data, so yours may go differently. Now and
then a model finishes without answering, so ask again.

Where a model can answer with or without thinking, each chat has a **Think first** switch, on to start with. Turning it
off is faster, but gets more wrong, often giving a confident total for the wrong dates. Some always think, e.g.
`qwen3:4b`, and have no switch. With thinking off, an answer from a model that could have thought shows once it's
finished, rather than as it's written.

A model has to load before its first answer, so that one takes longer. Ollama unloads a model that hasn't been used for
a while.

To compare models on questions with known answers, see
[Evaluating AI models](../development/testing.md#evaluating-ai-models).

## Memory

FinTrack asks Ollama for 16,384 tokens of context with every question, so you don't need to set it in Ollama. It has to
hold FinTrack's tools, what they return and the chat so far. `OLLAMA_CONTEXT_LENGTH` changes it. Too small and the model
can't see the tools, larger needs more memory.

## Settings

| Setting | Required | Description |
|---|---|---|
| `AI_ENABLED` | Yes | `true` turns AI on, off when not set. The next two do nothing without it. |
| `MCP_ENABLED` | No | `true` lets people connect their own AI clients, off when not set. |
| `CHAT_ENABLED` | No | `true` turns chat on, off when not set. Needs `OLLAMA_ENDPOINT`. |
| `OLLAMA_ENDPOINT` | With chat | The Ollama server, as an `http` or `https` address. |
| `OLLAMA_CONTEXT_LENGTH` | No | How many tokens a model reads at once, `16384` when not set. |

Set `FINTRACK_PUBLIC_URL` too, so links given to people's own [AI clients](../using/ai-clients.md) open FinTrack.

FinTrack won't start with a setting it can't use, such as chat on with no endpoint, and says which in its log.

## What's stored and sent

- Chats are stored encrypted, with the same keys as the rest of your data, and kept until the user deletes them.
- Chats are in the user's backup.
- The text read from receipts is stored encrypted with the document, in the core tables, so it stays searchable if you
  go back to the image without AI. Each user's receipts are read with their own model, once.
- Logs and traces have how long models took and how many tokens, never what was asked or answered.
- Answers never contain links, images or HTML. Text from banks and payers reaches the model, so this keeps anything
  hidden in it from sending data out through an answer.
- AI can only read. It has no way to change anything or make payments.

People can also connect their own AI clients, which send what they read wherever that client sends it. See
[Using FinTrack from AI clients](../using/ai-clients.md).

## Going back

Take `-ai` off `FINTRACK_VERSION`. AI's tables are left in the database, in case you return. To remove them, with
everyone's chats:

```sh
docker compose exec fintrack-postgres \
  sh -c 'PGPASSWORD="$POSTGRES_PASSWORD" psql -U postgres -d FinTrackDb -c "DROP SCHEMA ai CASCADE"'
```

> [!WARNING]
> This can't be undone. Only do it once you're running a plain tag.
