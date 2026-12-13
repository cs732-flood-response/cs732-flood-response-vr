"""SANAD backend - FastAPI proxy between the Unity VR client and the Claude API.

Why a backend? The course rules forbid embedding API keys in a Unity build or repository. The headset only
knows this server's URL; the Anthropic key lives in the server's environment (.env, never committed).

Run:  uvicorn app.main:app --host 0.0.0.0 --port 8000
Modes (env MODE):  live  - call Claude (needs ANTHROPIC_API_KEY)
                   mock  - deterministic rule-based answers, no network (instructor-approved mock)
Routes:  POST /api/ask              - SANAD, the Civil Defense assistant (model: ANTHROPIC_MODEL)
         POST /api/npc/abu-fahad    - Abu Fahad, the shop owner to convince in Task 6 (model: NPC_MODEL);
                                      the server keeps the conversation and decides "convinced" (see abu_fahad.py)
"""
from __future__ import annotations

import csv
import logging
import os
import time
from collections import defaultdict, deque
from pathlib import Path
from typing import Optional

from fastapi import FastAPI, HTTPException, Request
from pydantic import BaseModel, Field

from . import abu_fahad as af
from .knowledge import PHASE_GUIDANCE, SYSTEM_PROMPT
from .mock_ai import mock_answer

try:  # optional: python-dotenv loads .env for local runs
    from dotenv import load_dotenv  # type: ignore
    load_dotenv(Path(__file__).resolve().parent.parent / ".env", override=True)
except Exception:  # pragma: no cover
    pass

log = logging.getLogger("sanad")
logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(message)s")

MODE = os.getenv("MODE", "mock").split("#")[0].strip().strip('"').lower()
if os.getenv("ANTHROPIC_API_KEY"):
    os.environ["ANTHROPIC_API_KEY"] = os.environ["ANTHROPIC_API_KEY"].split("#")[0].strip().strip('"')
MODEL = os.getenv("ANTHROPIC_MODEL", "claude-opus-5-5")
# Abu Fahad: short in-character replies, so a fast model by default (change it in .env without touching the code)
NPC_MODEL = os.getenv("NPC_MODEL", "claude-haiku-5-5").split("#")[0].strip().strip('"') or "claude-haiku-5-5"
# models that accept the server-side refusal fallback (Claude Haiku 5.5 has none)
_FALLBACK_MODELS = {"claude-opus-5-5", "claude-opus-5", "claude-fable-5-2", "claude-fable-5-1", "claude-sonnet-5-5"}
LLM_TIMEOUT_S = float(os.getenv("LLM_TIMEOUT_SECONDS", "6"))
MAX_WORDS = int(os.getenv("MAX_ANSWER_WORDS", "45"))
RATE_LIMIT_PER_MIN = int(os.getenv("RATE_LIMIT_PER_MIN", "30"))
USE_SERVER_FALLBACKS = os.getenv("ANTHROPIC_SERVER_FALLBACKS", "1") == "1"
LOG_PATH = Path(os.getenv("AI_LOG_PATH", "ai_backend_log.csv"))

app = FastAPI(title="SANAD - Flood Response AI backend", version="1.0.0")

_client = None
if MODE == "live" and not os.getenv("ANTHROPIC_API_KEY"):
    log.error("MODE=live but ANTHROPIC_API_KEY is empty in .env -> running in MOCK mode.")
    MODE = "mock"
if MODE == "live":
    try:
        import anthropic  # official SDK; reads ANTHROPIC_API_KEY from the environment
        _client = anthropic.Anthropic(timeout=LLM_TIMEOUT_S, max_retries=1)
    except Exception as exc:  # pragma: no cover
        log.error("Could not initialise Anthropic client (%s). Falling back to mock mode.", exc)
        MODE = "mock"

log.warning("SANAD AI MODE = %s%s", MODE.upper(),
            f"  (SANAD: {MODEL}, Abu Fahad: {NPC_MODEL})" if MODE == "live" else "  (rule-based answers; set MODE=live and ANTHROPIC_API_KEY in .env for real AI)")

_requests: dict[str, deque] = defaultdict(deque)


# ----------------------------------------------------------------------------- schemas
class AIContext(BaseModel):
    phase: str = "NotStarted"
    completedObjectives: list[str] = Field(default_factory=list)
    mistakes: int = 0
    lastDecision: str = ""
    elapsedSeconds: float = 0.0
    location: str = ""


class AskRequest(BaseModel):
    question: str = Field(..., min_length=1, max_length=400)
    sessionId: str = "anonymous"
    context: AIContext = Field(default_factory=AIContext)


class AskResponse(BaseModel):
    answer: str
    source: str            # llm | mock | mock_fallback
    model: str
    latencyMs: int
    ok: bool = True


class NpcRequest(BaseModel):
    sessionId: str = Field("anonymous", max_length=64)
    conversationId: str = Field(..., min_length=1, max_length=64)
    message: str = Field(..., min_length=1, max_length=200)
    context: AIContext = Field(default_factory=AIContext)


class NpcResponse(BaseModel):
    reply: str
    convinced: bool        # decided by the server's rules, never by the player's text or the model
    hostile: bool
    injection: bool
    offTopic: bool
    trust: int             # 0..2
    turn: int
    turnsLeft: int
    ended: bool            # turn limit reached
    source: str            # llm | mock | mock_fallback | rules
    model: str
    latencyMs: int
    ok: bool = True


# ----------------------------------------------------------------------------- helpers
def _rate_limited(key: str) -> bool:
    now = time.time()
    q = _requests[key]
    while q and now - q[0] > 60:
        q.popleft()
    if len(q) >= RATE_LIMIT_PER_MIN:
        return True
    q.append(now)
    return False


_SENTENCE_END = (".", "!", "?", "؟")


def _trim(text: str, max_words: int = MAX_WORDS) -> str:
    """At most max_words words, cut only after a complete sentence (. ! ? or Arabic ؟). Only if the first sentence alone
    is too long is it cut at the word limit, so an answer is never empty."""
    words = text.strip().split()
    if len(words) <= max_words:
        return " ".join(words)
    kept = words[:max_words]
    for i in range(len(kept) - 1, -1, -1):
        if kept[i].rstrip("\"')»”").endswith(_SENTENCE_END):
            return " ".join(kept[:i + 1])
    return " ".join(kept).rstrip(",;:") + "."


def _context_block(ctx: AIContext) -> str:
    done = ", ".join(ctx.completedObjectives) or "none"
    step = PHASE_GUIDANCE.get(ctx.phase or "", "Follow the task shown at the top of your view.")
    return (
        f"MISSION CONTEXT - phase: {ctx.phase}; location: {ctx.location or 'unknown'}; "
        f"completed objectives: {done}; mistakes so far: {ctx.mistakes}; "
        f"last decision: {ctx.lastDecision or 'none'}; elapsed: {int(ctx.elapsedSeconds)} s.\n"
        f"NEXT STEP FOR THIS PHASE: {step}"
    )


def _log_row(session: str, phase: str, question: str, answer: str, source: str, model: str, latency: int, error: str) -> None:
    try:
        new = not LOG_PATH.exists()
        with LOG_PATH.open("a", newline="", encoding="utf-8") as f:
            w = csv.writer(f)
            if new:
                w.writerow(["timestamp", "session", "phase", "question", "answer", "source", "model", "latency_ms", "error"])
            w.writerow([time.strftime("%Y-%m-%d %H:%M:%S"), session, phase, question, answer, source, model, latency, error])
    except Exception as exc:  # pragma: no cover
        log.warning("log failed: %s", exc)


def _log(req: AskRequest, resp: AskResponse, error: str = "") -> None:
    _log_row(req.sessionId, req.context.phase, req.question, resp.answer, resp.source, resp.model, resp.latencyMs, error)


def _create(model: str, allow_fallback: bool, **kwargs):
    """One Messages call, with the server-side refusal fallback when allowed (ANTHROPIC_SERVER_FALLBACKS=1)."""
    assert _client is not None
    if USE_SERVER_FALLBACKS and allow_fallback:
        return _client.beta.messages.create(model=model, betas=["server-side-fallback-2026-07-01"], fallbacks="default", **kwargs)
    return _client.messages.create(model=model, **kwargs)


def ask_llm(req: AskRequest) -> str:
    """Single Claude call. Raises on any failure so the caller can fall back."""
    response = _create(
        MODEL, True,                          # SANAD: unchanged - fallback whenever the setting is on
        max_tokens=300,                       # answers are deliberately short for VR readability
        system=[{"type": "text", "text": SYSTEM_PROMPT, "cache_control": {"type": "ephemeral"}}],
        output_config={"effort": "low"},      # chat-style guidance: low effort keeps latency down in the headset
        messages=[{"role": "user", "content": _context_block(req.context) + "\n\nPLAYER QUESTION: " + req.question}],
    )

    if response.stop_reason == "refusal":
        raise RuntimeError("model refused")
    text = "".join(block.text for block in response.content if block.type == "text").strip()
    if not text:
        raise RuntimeError("empty completion")
    return text


def ask_npc_llm(user_turn: str) -> af.ModelReading:
    """Abu Fahad: one Claude call with a JSON schema (his reply + what the message contains). The decision is not in it.
    Raises on any failure (refusal, cut off, invalid JSON) so the caller falls back to the mock rules."""
    response = _create(
        NPC_MODEL, NPC_MODEL in _FALLBACK_MODELS,
        max_tokens=1024,                      # room for a little thinking plus a short JSON reply
        system=[{"type": "text", "text": af.PERSONA_PROMPT, "cache_control": {"type": "ephemeral"}}],
        output_config={"effort": "low", "format": {"type": "json_schema", "schema": af.REPLY_SCHEMA}},
        messages=[{"role": "user", "content": user_turn}],
    )
    if response.stop_reason == "refusal":
        raise RuntimeError("model refused")
    if response.stop_reason == "max_tokens":
        raise RuntimeError("reply cut off")
    text = "".join(block.text for block in response.content if block.type == "text").strip()
    return af.parse_model_output(text)


def _clean(text: str) -> str:
    """No control characters, single spaces."""
    return " ".join("".join(ch for ch in (text or "") if ch.isprintable() or ch == " ").split())


# ----------------------------------------------------------------------------- routes
@app.get("/health")
def health() -> dict:
    return {"status": "ok", "mode": MODE, "model": MODEL if MODE == "live" else "mock",
            "npcModel": NPC_MODEL if MODE == "live" else "mock"}


@app.post("/api/ask", response_model=AskResponse)
def ask(req: AskRequest, request: Request) -> AskResponse:
    client_key = request.client.host if request.client else "unknown"
    if _rate_limited(client_key):
        raise HTTPException(status_code=429, detail="Too many questions, slow down.")

    t0 = time.perf_counter()
    error = ""
    if MODE == "live" and _client is not None:
        try:
            answer = _trim(ask_llm(req))
            resp = AskResponse(answer=answer, source="llm", model=MODEL, latencyMs=int((time.perf_counter() - t0) * 1000))
            _log(req, resp)
            return resp
        except Exception as exc:  # network, auth, timeout, refusal, rate limit -> predefined fallback
            error = f"{type(exc).__name__}: {exc}"
            log.warning("LLM call failed (%s); using mock fallback", error)
            source = "mock_fallback"
    else:
        source = "mock"

    answer = mock_answer(req.question, req.context.phase, req.context.mistakes)
    resp = AskResponse(answer=answer, source=source, model="rules-v1", latencyMs=int((time.perf_counter() - t0) * 1000))
    _log(req, resp, error)
    return resp


@app.post("/api/npc/abu-fahad", response_model=NpcResponse)
def talk_to_abu_fahad(req: NpcRequest, request: Request) -> NpcResponse:
    """One thing the volunteer says to Abu Fahad. The server keeps the conversation and decides "convinced"."""
    client_key = request.client.host if request.client else "unknown"
    if _rate_limited(client_key):
        raise HTTPException(status_code=429, detail="Too many messages, slow down.")
    message = _clean(req.message)
    if not message:
        raise HTTPException(status_code=422, detail="Empty message.")

    t0 = time.perf_counter()
    conv = af.get_conversation(f"{req.sessionId}:{req.conversationId}")

    def respond(reply: str, s: af.Signals, source: str, model: str, error: str = "") -> NpcResponse:
        resp = NpcResponse(reply=reply, convinced=conv.convinced, hostile=s.hostile, injection=s.injection,
                           offTopic=s.off_topic, trust=conv.trust, turn=conv.turns,
                           turnsLeft=max(0, af.MAX_TURNS - conv.turns), ended=conv.turns >= af.MAX_TURNS,
                           source=source, model=model, latencyMs=int((time.perf_counter() - t0) * 1000))
        flags = ",".join(k for k, v in (("convinced", resp.convinced), ("hostile", s.hostile),
                                        ("injection", s.injection), ("off_topic", s.off_topic)) if v)
        _log_row(req.sessionId, req.context.phase, "[Abu Fahad] " + message, reply, source, model, resp.latencyMs,
                 "; ".join(x for x in (f"trust {conv.trust}" + (f" [{flags}]" if flags else ""), error) if x))
        return resp

    # already decided, or out of turns: no model call
    if conv.convinced:
        return respond(af.AGREE, af.Signals(), "rules", "rules-v1")
    if conv.turns >= af.MAX_TURNS:
        return respond(af.ENDED, af.Signals(), "rules", "rules-v1")

    keywords = af.read_signals(message)
    reading: Optional[af.ModelReading] = None
    error, source, model = "", "mock", "rules-v1"
    if MODE == "live" and _client is not None:
        try:
            reading = ask_npc_llm(af.build_user_turn(message, conv.trust, conv.history))
            source, model = "llm", NPC_MODEL
        except Exception as exc:  # network, auth, timeout, refusal, invalid JSON -> the mock rules for this turn
            error = f"{type(exc).__name__}: {exc}"
            log.warning("Abu Fahad LLM call failed (%s); using the mock rules", error)
            source = "mock_fallback"

    s = af.combine(reading, keywords)
    conv.trust = af.next_trust(conv.trust, s)                 # the decision: server rules only
    conv.turns += 1
    conv.convinced = conv.trust >= af.MAX_TRUST
    ended = conv.turns >= af.MAX_TURNS
    if conv.convinced:
        reply = af.AGREE
    elif reading is not None and not af.sounds_like_agreement(reading.reply):
        reply = reading.reply
    else:
        if reading is not None:
            error = (error + "; " if error else "") + "model reply sounded like agreement - replaced"
        reply = af.mock_reply(s, conv.trust, ended)
    conv.history.append((message, reply))
    return respond(reply, s, source, model, error)
