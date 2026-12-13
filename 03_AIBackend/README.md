# SANAD backend (03_AIBackend)

FastAPI service that sits between the Unity VR client and the Claude API. The headset never holds an API key.

| Endpoint | Purpose |
|---|---|
| `GET /health` | mode + model, used by the Unity client at start-up |
| `POST /api/ask` | `{question, sessionId, context{phase, completedObjectives, mistakes, lastDecision, elapsedSeconds, location}}` -> `{answer, source, model, latencyMs, ok}` |
| `POST /api/npc/abu-fahad` | Task 3. `{sessionId, conversationId, message (1-200 chars), context}` -> `{reply, convinced, hostile, injection, offTopic, trust, turn, turnsLeft, ended, source, model, latencyMs, ok}` |

## Abu Fahad (Task 3)
`app/abu_fahad.py`. The model (`NPC_MODEL`, default `claude-haiku-5-5`, effort `low`) only plays him and reports, as validated JSON,
what the player's message contains (respect, a safety reason, an order or threat, off-topic, an attempt to change the
instructions). **The server decides "convinced"** with fixed rules: respect + a reason = trust +1, an order/threat = -1,
injection or off-topic = no change, trust 2 = convinced (his agreement line is fixed server text). Keyword checks for
injection and threats always run as well; a model reply that sounds like agreement while the server says "not yet" is
replaced; the player's text is fenced in `<player_message>` tags as untrusted data; max 8 turns per conversation.
Any model failure (timeout, refusal, invalid JSON) falls back to the same rules for that turn (`source: "mock_fallback"`).
The Unity client runs the same rules when the server is unreachable (`AbuFahadRules.cs`).

## Modes
* `MODE=mock` (default) - deterministic rule engine (`app/mock_ai.py`). No network, no key. Instructor-approved mock for demos and marking.
* `MODE=live` - Claude (`claude-opus-5-5` by default) with the field guide as a cached system prompt, `effort: low` for fast replies, a 6 s timeout and server-side refusal fallback. **Any failure (timeout, auth, 429, refusal, empty answer) automatically returns the mock answer with `source: "mock_fallback"`.**

The Unity client adds a third layer: if this server is unreachable it uses `FallbackKnowledgeBase.cs` in the headset.

## Run (Windows)
```powershell
cd 03_AIBackend
.\run.ps1          # creates .venv, installs, prints the LAN URL, starts on :8000
```
For live mode: `copy .env.example .env`, put your key in `ANTHROPIC_API_KEY=` and set `MODE=live`.
Allow TCP 8000 through Windows Firewall so the Quest (same Wi-Fi) can reach it, then set `backendUrl` in
`02_UnityProject/FloodResponseVR/Assets/Resources/Config/ai_config.json`.

## Test
```bash
python -m pytest -q
```
The tests always run in mock mode (they force it, even if your `.env` says `MODE=live`), so they never call the API.
Live smoke test (needs a key): `python tools/live_ai_test.py` from the repository root writes real LLM answers for AI-1..AI-5 to `05_Testing/AI_Live_Test_Output.md`.

## Security notes
* `.env` is git-ignored; only `.env.example` (no secrets) is committed.
* Per-IP rate limit (30/min), question length limit (400 chars), answers trimmed to 45 words.
* The system prompt restricts SANAD to the field guide, forbids real-world emergency advice and redirects real emergencies to 911.
