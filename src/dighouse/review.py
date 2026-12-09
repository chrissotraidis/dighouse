"""Second opinions and bulk vision requests asked straight of official provider APIs (OpenAI, Anthropic) or an
explicitly configured local OpenAI-compatible server (SAFE_LOOP S2, S3).

Each second opinion sends the whole tile a find is on, in composite and local relief, with the find ringed and the
model asked to say what is in the ring before it judges (FIND_LOOP G3). Consumer subscriptions are never proxied
through third-party routers or `claude -p` subprocesses."""

from __future__ import annotations

import base64
import io
import json
import os
import time
from concurrent.futures import ThreadPoolExecutor
from urllib.parse import urlparse

import httpx

from . import ledger, national, spend
from .project import Project, today, without_coordinates

OPENAI_API = "https://api.openai.com/v1/responses"
ANTHROPIC_API = "https://api.anthropic.com/v1/messages"
ANTHROPIC_VERSION = "2023-06-01"

QUESTION = ("You are giving an independent second opinion on a possible archaeological feature in lidar of bare ground. "
            "The two pictures show the same tile, north up: a composite view and a local relief view. The feature is inside "
            "the orange ring. Judge only what is inside the ring, not the rest of the tile. First say in a few words what is "
            "inside the ring, then whether it looks built by people. Reply with JSON only: "
            '{"inside_ring": "a few words", "agrees": true if it looks built, false if not, "note": "one sentence"}.')
# The ring and "say what is in it first" (FIND_LOOP G3): rated on 102 views of known ground with Sonnet, a "built" from
# the second model was right 19 times in 27 with the ring, against 18 in 52 with the place given in words, and it found
# as many of the published features (19 of 24, against 18).
RING_M = 25
_client = httpx.Client(timeout=180)


def crops(p: Project, cid: str) -> tuple[list[str], str]:
    """The tile a find is on, as two pictures (composite and local relief) with the find ringed, and the question."""
    from PIL import ImageDraw
    from . import tiles
    loc = p.load("locations")[cid]
    t = p.load("tiles")[loc["tile"]]
    res = p.load("terrains")[t["terrain"]]["res"]
    out = []
    for style in ("composite", "local_relief"):
        img = tiles.tile_image(p, loc["tile"], style).convert("RGB").resize((768, 768))
        rad = 768 * RING_M / (t["window"][3] * res)
        cx, cy = loc.get("x", 0.5) * 768, loc.get("y", 0.5) * 768
        ImageDraw.Draw(img).ellipse([cx - rad, cy - rad, cx + rad, cy + rad], outline=(255, 140, 0), width=4)
        buf = io.BytesIO()
        img.save(buf, format="PNG")
        out.append("data:image/png;base64," + base64.b64encode(buf.getvalue()).decode())
    return out, QUESTION


def _api_key(name: str, env_var: str) -> str:
    """Read an API key from Dighouse's keys.json (via national.access_key) or the standard environment variable."""
    return national.access_key(name) or os.environ.get(env_var, "").strip()


def local_base_url() -> str:
    """Base URL of a user-configured local OpenAI-compatible vision server (such as Ollama or LM Studio), or empty.
    Never allows OpenCodex's default port (10100)."""
    raw = (os.environ.get("DIGHOUSE_LOCAL_URL", "").strip() or national.access_key("local_base_url")).rstrip("/")
    if not raw:
        return ""
    parsed = urlparse(raw)
    if parsed.port == 10100:
        raise RuntimeError("Port 10100 (OpenCodex) is blocked to protect your accounts. Point DIGHOUSE_LOCAL_URL at Ollama, LM Studio or MLX instead.")
    return raw


def local_model_name() -> str:
    """Configured local vision model name from DIGHOUSE_LOCAL_MODEL or keys.json (`local_model`), or empty."""
    return os.environ.get("DIGHOUSE_LOCAL_MODEL", "").strip() or national.access_key("local_model")


RETRY_STATUSES = frozenset({429, 500, 502, 503, 504, 529})


def post_with_retry(
    client: httpx.Client,
    url: str,
    *,
    headers: dict[str, str],
    payload: dict,
    max_attempts: int = 4,
    sleep_fn=time.sleep,
) -> httpx.Response:
    """POST JSON with bounded retries on HTTP 429 / 5xx and transient transport errors, honoring Retry-After."""
    last_exc: Exception | None = None
    for attempt in range(max_attempts):
        try:
            r = client.post(url, headers=headers, json=payload)
        except httpx.TransportError as exc:
            last_exc = exc
            if attempt + 1 >= max_attempts:
                raise RuntimeError(f"Network error calling {urlparse(url).hostname}: {exc}") from exc
            sleep_fn(min(8.0, float(2 ** attempt)))
            continue
        if r.status_code not in RETRY_STATUSES or attempt + 1 >= max_attempts:
            return r
        retry_after = r.headers.get("retry-after", "").strip()
        try:
            delay = min(15.0, max(0.5, float(retry_after)))
        except ValueError:
            delay = min(8.0, float(2 ** attempt))
        sleep_fn(delay)
    raise RuntimeError(str(last_exc or "Request failed after retries"))


def default_sort_model() -> str | None:
    """The default vision model for bulk tile screening, chosen from the official API keys or local server configured."""
    override = os.environ.get("DIGHOUSE_SORT_MODEL", "").strip()
    if override:
        if override.startswith("openai/") and _api_key("openai_api_key", "OPENAI_API_KEY"):
            return override
        if override.startswith("anthropic/") and _api_key("anthropic_api_key", "ANTHROPIC_API_KEY"):
            return override
        if override.startswith("local/") and local_base_url():
            return override
        if "/" not in override and _api_key("openai_api_key", "OPENAI_API_KEY"):
            return "openai/" + override
    if _api_key("openai_api_key", "OPENAI_API_KEY"):
        return "openai/gpt-6.1-terra"
    if _api_key("anthropic_api_key", "ANTHROPIC_API_KEY"):
        return "anthropic/claude-haiku-5-5"
    if local_base_url() and local_model_name():
        return "local/" + local_model_name()
    return None


def direct_available() -> bool:
    """Whether an official API key or a local vision server is configured for bulk screening."""
    return default_sort_model() is not None


def _error_text(response: httpx.Response) -> str:
    try:
        d = response.json()
        err = d.get("error")
        if isinstance(err, dict):
            return str(err.get("message") or err)[:300]
        if err:
            return str(err)[:300]
    except ValueError:
        pass
    return f"HTTP {response.status_code}"


def _ask_openai(model: str, images: list[str], question: str, project: Project | None = None, system: str = "") -> str:
    spend.check_cap(project, model="openai/" + model)
    key = _api_key("openai_api_key", "OPENAI_API_KEY")
    if not key:
        raise RuntimeError("No OpenAI API key is set. Add one in Settings, Account and models.")
    content = [{"type": "input_text", "text": question}] + [{"type": "input_image", "image_url": u} for u in images]
    payload: dict = {"model": model, "input": [{"role": "user", "content": content}], "stream": False}
    if system:
        payload["instructions"] = system
    r = post_with_retry(_client, OPENAI_API, headers={"Authorization": f"Bearer {key}"}, payload=payload)
    if r.status_code >= 400:
        raise RuntimeError(_error_text(r))
    d = r.json()
    in_tok, out_tok, c_read, c_write = spend.extract_usage(d)
    spend.record("openai/" + model, in_tok, out_tok, project=project, cache_read_tokens=c_read, cache_write_tokens=c_write)
    text = d.get("output_text") or "".join(
        c.get("text", "") for o in d.get("output", []) for c in (o.get("content") or []) if isinstance(c, dict)
    )
    if not text:
        raise RuntimeError(_error_text(r))
    return text


def _ask_anthropic(model: str, images: list[str], question: str, project: Project | None = None, system: str = "") -> str:
    spend.check_cap(project, model="anthropic/" + model)
    key = _api_key("anthropic_api_key", "ANTHROPIC_API_KEY")
    if not key:
        raise RuntimeError("No Anthropic API key is set. Add one in Settings, Account and models.")
    content = [{"type": "text", "text": question}] + [
        {"type": "image", "source": {"type": "base64", "media_type": u[5:u.index(";")], "data": u.split(",", 1)[1]}}
        for u in images
    ]
    payload: dict = {"model": model, "max_tokens": 1024, "messages": [{"role": "user", "content": content}]}
    if system:
        # Prompt caching keeps the shared feature guide warm across tiles in a bulk sweep.
        payload["system"] = [{"type": "text", "text": system, "cache_control": {"type": "ephemeral"}}]
    r = post_with_retry(
        _client,
        ANTHROPIC_API,
        headers={"x-api-key": key, "anthropic-version": ANTHROPIC_VERSION},
        payload=payload,
    )
    if r.status_code >= 400:
        raise RuntimeError(_error_text(r))
    d = r.json()
    in_tok, out_tok, c_read, c_write = spend.extract_usage(d)
    spend.record("anthropic/" + model, in_tok, out_tok, project=project, cache_read_tokens=c_read, cache_write_tokens=c_write)
    text = "".join(c.get("text", "") for c in d.get("content", []) if isinstance(c, dict) and c.get("type") == "text")
    if not text:
        raise RuntimeError(_error_text(r))
    return text


def _ask_local(model: str, images: list[str], question: str, project: Project | None = None, system: str = "") -> str:
    base = local_base_url()
    if not base:
        raise RuntimeError("No local vision server is set (Settings, Account and models, or DIGHOUSE_LOCAL_URL).")
    content = [{"type": "text", "text": question}] + [{"type": "image_url", "image_url": {"url": u}} for u in images]
    headers = {}
    if key := os.environ.get("DIGHOUSE_LOCAL_API_KEY", "").strip():
        headers["Authorization"] = f"Bearer {key}"
    messages = ([{"role": "system", "content": system}] if system else []) + [{"role": "user", "content": content}]
    r = post_with_retry(
        _client,
        f"{base}/chat/completions",
        headers=headers,
        payload={"model": model, "messages": messages, "stream": False},
    )
    if r.status_code >= 400:
        raise RuntimeError(_error_text(r))
    d = r.json()
    in_tok, out_tok, c_read, c_write = spend.extract_usage(d)
    spend.record("local/" + model, in_tok, out_tok, project=project, cache_read_tokens=c_read, cache_write_tokens=c_write)
    choices = d.get("choices") or []
    msg = (choices[0].get("message") or {}) if choices else {}
    text = msg.get("content") or ""
    if not text:
        raise RuntimeError(_error_text(r))
    return str(text)


def ask_raw(model: str, images: list[str], question: str, project: Project | None = None, system: str = "") -> str:
    """Send images and a question to an official provider API (openai/..., anthropic/...) or local/... server."""
    if model.startswith("anthropic/"):
        return _ask_anthropic(model.removeprefix("anthropic/"), images, question, project=project, system=system)
    if model.startswith("openai/"):
        return _ask_openai(model.removeprefix("openai/"), images, question, project=project, system=system)
    if model.startswith("local/"):
        return _ask_local(model.removeprefix("local/"), images, question, project=project, system=system)
    if "/" not in model:
        return _ask_openai(model, images, question, project=project, system=system)
    raise RuntimeError(
        f"Unsupported model route '{model}'. Dighouse calls official OpenAI or Anthropic APIs (or a local server), "
        "not third-party routers or consumer subscription wrappers."
    )


def ask(model: str, images: list[str], question: str, project: Project | None = None) -> tuple[bool, str]:
    """One model's verdict on the pictures: (looks built, one sentence). Raises with the provider's words when it fails."""
    text = ask_raw(model, images, question, project=project)
    v = json.loads(text[text.find("{"): text.rfind("}") + 1])
    return bool(v["agrees"]), str(v.get("note", ""))[:300]


def second_opinions(project: str, candidates: list[str], models: list[tuple[str, str]], at_once: int = 4) -> dict:
    """Ask for each find in turn down the list of (model id, name) until one answers, at_once finds at a time. A model
    that fails is not asked again in this call. Writes second_look (or second_look_failed) on each record."""
    p = Project(project).check()
    refused: dict[str, str] = {}

    def one(cid: str) -> dict:
        try:
            images, question = crops(p, cid)
        except Exception as exc:
            return {"candidate": cid, "failed": f"no ground on this {system.COMPUTER} to show ({str(exc)[:120]})"}
        last = "no second-opinion model is offered"
        for model, name in models:
            if model in refused:
                continue
            try:
                agrees, note = ask(model, images, question, project=p)
            except spend.SpendCapReached as exc:
                last = str(exc)[:200]
                refused[model] = last
                break
            except (ValueError, KeyError) as exc:   # an answer that is not the JSON asked for: try the next model for this find
                last = f"{name}: no usable answer ({str(exc)[:120]})"
                continue
            except Exception as exc:
                last = f"{name}: {str(exc)[:200]}"
                refused[model] = str(exc)[:200]
                continue
            meta, _ = ledger.get(p, cid)
            if name.strip().lower() == meta["flagged_by"].strip().lower():
                continue
            ledger.set_check(p, cid, "second_look", {"agrees": agrees, "model": name, "note": without_coordinates(note)})
            return {"candidate": cid, "model": name, "agrees": agrees}
        ledger.set_check(p, cid, "second_look_tried", {"model": "all second-opinion models", "reason": without_coordinates(last)[:300],
                                                       "date": today()})
        return {"candidate": cid, "failed": last}

    with ThreadPoolExecutor(max(1, at_once)) as pool:
        rows = list(pool.map(one, candidates))
    answered = [r for r in rows if "model" in r]
    if answered:
        p.note(f"Second opinions on {len(answered)} finds, asked straight of the model: " + ", ".join(sorted({r['model'] for r in answered})))
    return {"answered": answered, "failed": [r for r in rows if "failed" in r], "models_set_aside": refused, "spend": spend.summary(p)}
