"""Direct official API checks for second opinions and bulk tile screening (SAFE_LOOP S1, S2, S3):
OpenAI Responses API, Anthropic Messages API, optional local OpenAI-compatible server, refusal of
deprecated proxies and `claude -p` wrappers, and guardrails ensuring neither remains in the codebase."""

from __future__ import annotations

import json
from pathlib import Path

import httpx
import pytest

from dighouse import review, triage


def _mock_client(handler):
    return httpx.Client(transport=httpx.MockTransport(handler))


def test_anthropic_direct_api_answer_is_read(tmp_path, monkeypatch):
    seen = {}

    def handle(request: httpx.Request) -> httpx.Response:
        seen["url"] = str(request.url)
        seen["api_key"] = request.headers.get("x-api-key")
        seen["version"] = request.headers.get("anthropic-version")
        seen["body"] = json.loads(request.content)
        return httpx.Response(
            200,
            json={"content": [{"type": "text", "text": '{"inside_ring": "a round mound", "agrees": true, "note": "Clear round earthwork."}'}]},
        )

    keys_file = tmp_path / "keys.json"
    keys_file.write_text(json.dumps({"anthropic_api_key": "sk-ant-test-123"}))
    monkeypatch.setenv("DIGHOUSE_KEYS", str(keys_file))
    monkeypatch.setattr(review, "_client", _mock_client(handle))

    agrees, note = review.ask("anthropic/claude-sonnet-5-5", ["data:image/png;base64,AAAA"], "Is it built?")
    assert agrees is True and note == "Clear round earthwork."
    assert seen["url"] == review.ANTHROPIC_API
    assert seen["api_key"] == "sk-ant-test-123"
    assert seen["version"] == review.ANTHROPIC_VERSION
    assert seen["body"]["model"] == "claude-sonnet-5-5"
    content = seen["body"]["messages"][0]["content"]
    assert [c["type"] for c in content] == ["text", "image"]
    assert content[1]["source"]["media_type"] == "image/png"


def test_openai_direct_api_answer_is_read(tmp_path, monkeypatch):
    seen = {}

    def handle(request: httpx.Request) -> httpx.Response:
        seen["url"] = str(request.url)
        seen["auth"] = request.headers.get("authorization")
        seen["body"] = json.loads(request.content)
        return httpx.Response(
            200,
            json={"output_text": '{"inside_ring": "flat ground", "agrees": false, "note": "Natural slope."}'},
        )

    keys_file = tmp_path / "keys.json"
    keys_file.write_text(json.dumps({"openai_api_key": "sk-openai-test-456"}))
    monkeypatch.setenv("DIGHOUSE_KEYS", str(keys_file))
    monkeypatch.setattr(review, "_client", _mock_client(handle))

    agrees, note = review.ask("openai/gpt-6-luna", ["data:image/png;base64,BBBB"], "Is it built?")
    assert agrees is False and note == "Natural slope."
    assert seen["url"] == review.OPENAI_API
    assert seen["auth"] == "Bearer sk-openai-test-456"
    assert seen["body"]["model"] == "gpt-6-luna"
    content = seen["body"]["input"][0]["content"]
    assert [c["type"] for c in content] == ["input_text", "input_image"]


def test_local_vision_server_answer_is_read(monkeypatch):
    seen = {}

    def handle(request: httpx.Request) -> httpx.Response:
        seen["url"] = str(request.url)
        seen["body"] = json.loads(request.content)
        return httpx.Response(
            200,
            json={"choices": [{"message": {"content": '{"inside_ring": "bank", "agrees": true, "note": "Low bank."}'}}]},
        )

    monkeypatch.setenv("DIGHOUSE_LOCAL_URL", "http://127.0.0.1:11434/v1")
    monkeypatch.setattr(review, "_client", _mock_client(handle))

    agrees, note = review.ask("local/qwen2.5-vl", ["data:image/png;base64,CCCC"], "Is it built?")
    assert agrees is True and note == "Low bank."
    assert seen["url"] == "http://127.0.0.1:11434/v1/chat/completions"
    assert seen["body"]["model"] == "qwen2.5-vl"


def test_deprecated_proxy_and_cli_routes_are_refused():
    for bad in ("claude-code/claude-sonnet", "primary/gpt-6-luna", "opencode-go/kimi-k3"):
        with pytest.raises(RuntimeError, match="official OpenAI or Anthropic APIs"):
            review.ask(bad, ["data:image/png;base64,AAAA"], "Is it built?")


def test_missing_api_keys_disable_bulk_screening_cleanly(tmp_path, monkeypatch):
    monkeypatch.setenv("DIGHOUSE_KEYS", str(tmp_path / "missing.json"))
    for var in ("OPENAI_API_KEY", "ANTHROPIC_API_KEY", "DIGHOUSE_OPENAI_API_KEY_TOKEN",
                "DIGHOUSE_ANTHROPIC_API_KEY_TOKEN", "DIGHOUSE_LOCAL_URL", "DIGHOUSE_SORT_MODEL"):
        monkeypatch.delenv(var, raising=False)
    assert review.direct_available() is False
    assert review.default_sort_model() is None

    # Adding an Anthropic key makes bulk screening available through Anthropic's official API.
    (tmp_path / "missing.json").write_text(json.dumps({"anthropic_api_key": "sk-ant-test"}))
    assert review.direct_available() is True
    assert review.default_sort_model() == "anthropic/claude-haiku-5-5"

    # Adding an OpenAI key prefers OpenAI's low-cost benchmarked vision model.
    (tmp_path / "missing.json").write_text(json.dumps({"openai_api_key": "sk-openai-test", "anthropic_api_key": "sk-ant-test"}))
    assert review.default_sort_model() == "openai/gpt-6.1-terra"


def test_no_opencodex_router_or_claude_p_remains_in_source():
    root = Path(__file__).parent.parent
    files = list((root / "src" / "dighouse").glob("*.py")) + list((root / "app" / "Sources" / "Dighouse").glob("*.swift"))
    files += [f for folder in ("Dighouse.Core", "Dighouse.App") for f in (root / "windows" / folder).rglob("*.cs") if not {"bin", "obj"}.intersection(f.parts)]
    for f in files:
        text = f.read_text(encoding="utf-8")
        assert "127.0.0.1:10100" not in text, f"{f.name} still references OpenCodex port 10100"
        assert "lidge-jun/opencodex" not in text, f"{f.name} still links to OpenCodex"
        assert '"-p", "--safe-mode"' not in text, f"{f.name} still spawns claude -p"
        assert "ask_claude_code" not in text, f"{f.name} still defines ask_claude_code"
