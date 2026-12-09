"""Offline tests for API spend caps (SAFE_LOOP S8), the provider-agnostic Python agent loop (SAFE_LOOP S9),
and the API cost measurement dry run (SAFE_LOOP S7)."""

from __future__ import annotations

import json
import subprocess
import sys
from pathlib import Path

import httpx
import numpy as np
import pytest

from dighouse import agent, ledger, review, spend, terrain as T, tiles, triage
from dighouse.project import Project


def _make_project(root: Path) -> Project:
    p = Project.create(root, "Spend test", "Verify spend caps and agent loop.", [0.0, 0.0, 0.004, 0.004])
    n = 400
    xs, ys = np.meshgrid(np.arange(n, dtype=np.float32), np.arange(n, dtype=np.float32))
    z = 100.0 + 1.5 * np.exp(-((xs - 100) ** 2 + (ys - 100) ** 2) / (2 * 10.0 ** 2))
    tif = p.path("data", "terrain", "syn.tif")
    tif.parent.mkdir(parents=True, exist_ok=True)
    T.save_terrain(tif, z, np.zeros_like(z), np.zeros(z.shape, dtype=bool), 500000.0, 4400000.0, 1.0, 32617)
    p.save("terrains", {"T-001": {"id": "T-001", "dataset": "synthetic:test", "file": p.rel(tif), "res": 1.0,
                                  "area_km2": 0.16, "ground_per_m2": 2.0, "epsg": 32617,
                                  "box": [500000.0, 4399600.0, 500400.0, 4400000.0]}})
    tiles.make_tiles(p, "T-001", tile_m=200.0, overlap_m=0.0)
    return p


def test_spend_tracking_and_cap_enforcement(tmp_path, monkeypatch):
    spend.reset_session()
    p = _make_project(tmp_path / "proj")
    keys = tmp_path / "keys.json"
    keys.write_text(json.dumps({"spend_cap_usd": "0.05"}))
    monkeypatch.setenv("DIGHOUSE_KEYS", str(keys))
    monkeypatch.delenv("DIGHOUSE_SPEND_CAP_USD", raising=False)

    assert spend.configured_cap() == pytest.approx(0.05)
    assert spend.cost_usd("local/qwen-vl", 500_000, 100_000) == 0.0

    # Record $0.03 on Sonnet 5.5 ($3/1M in -> 10,000 in = $0.03), still under $0.05 cap.
    s1 = spend.record("anthropic/claude-sonnet-5-5", 10_000, 0, project=p)
    assert s1["usd"] == pytest.approx(0.03, abs=1e-4)
    assert s1["remaining_usd"] == pytest.approx(0.02, abs=1e-4)
    spend.check_cap(p, model="anthropic/claude-sonnet-5-5")

    # Record another $0.03 -> $0.06 total, exceeding $0.05 cap.
    spend.record("anthropic/claude-sonnet-5-5", 10_000, 0, project=p)
    with pytest.raises(spend.SpendCapReached, match=r"\$0\.05"):
        spend.check_cap(p, model="anthropic/claude-sonnet-5-5")

    # Local models cost $0 and are never blocked by the dollar cap.
    spend.check_cap(p, model="local/qwen-vl")


def test_triage_and_second_opinions_stop_at_spend_cap(tmp_path, monkeypatch):
    spend.reset_session()
    p = _make_project(tmp_path / "proj-cap")
    keys = tmp_path / "keys.json"
    keys.write_text(json.dumps({"openai_api_key": "sk-test", "spend_cap_usd": "0.01"}))
    monkeypatch.setenv("DIGHOUSE_KEYS", str(keys))
    monkeypatch.delenv("DIGHOUSE_SPEND_CAP_USD", raising=False)

    calls = 0

    def handle(_request: httpx.Request) -> httpx.Response:
        nonlocal calls
        calls += 1
        # 20,000 input tokens at $0.75/1M = $0.015 > $0.01 cap after the first call.
        return httpx.Response(
            200,
            json={
                "output_text": '{"verdict": "possible", "note": "A low rise.", "spots": []}',
                "usage": {"input_tokens": 20_000, "output_tokens": 100},
            },
        )

    monkeypatch.setattr(review, "_client", httpx.Client(transport=httpx.MockTransport(handle)))
    got = triage.sort_tiles(str(p.root), model="openai/gpt-6.1-terra", at_once=1)
    assert got["cap_reached"] is True
    assert calls == 1
    assert got["spend"]["usd"] > 0.01

    # Second opinions on the same project also stop immediately before spending more.
    first_tile = next(iter(p.load("tiles", {})))
    meta = ledger.create(p, "Rise", first_tile, (0.001, 0.001), "Test rise.", "agent", at=(0.5, 0.5))
    res = review.second_opinions(str(p.root), [meta["id"]], [("openai/gpt-6-luna", "GPT-6 Luna")], at_once=1)
    assert not res["answered"]
    assert res["models_set_aside"]
    assert calls == 1


def test_agent_hides_person_only_tools():
    names = {t["name"] for t in agent.tool_specs()}
    assert "list_tests" in names
    assert "view_tile" in names
    for hidden in agent.AGENT_HIDDEN_TOOLS:
        assert hidden not in names
    blocks, is_err = agent.execute_tool("decide_many", {})
    assert is_err is True and "reserved" in blocks[0]["text"]


def test_agent_anthropic_tool_loop_with_image_and_spend(tmp_path, monkeypatch):
    spend.reset_session()
    p = _make_project(tmp_path / "proj-ant")
    keys = tmp_path / "keys.json"
    keys.write_text(json.dumps({"anthropic_api_key": "sk-ant-test"}))
    monkeypatch.setenv("DIGHOUSE_KEYS", str(keys))
    monkeypatch.delenv("DIGHOUSE_SPEND_CAP_USD", raising=False)

    # Mock execute_tool to return both text and an image block so multimodal tool_result plumbing is tested.
    def fake_exec(name: str, arguments: dict):
        assert name == "list_tests"
        return [{"type": "text", "text": "[]"}, {"type": "image", "media_type": "image/png", "data": "AAAA"}], False

    monkeypatch.setattr(agent, "execute_tool", fake_exec)

    seen_requests = []

    def handle(request: httpx.Request) -> httpx.Response:
        body = json.loads(request.content)
        seen_requests.append(body)
        if len(seen_requests) == 1:
            return httpx.Response(200, json={
                "content": [{"type": "tool_use", "id": "tu_1", "name": "list_tests", "input": {}}],
                "usage": {"input_tokens": 1000, "output_tokens": 200},
            })
        return httpx.Response(200, json={
            "content": [{"type": "text", "text": "Checked the blind tests list."}],
            "usage": {"input_tokens": 1200, "output_tokens": 100},
        })

    monkeypatch.setattr(agent, "_agent_client", httpx.Client(transport=httpx.MockTransport(handle)))
    events = []
    res = agent.run("List blind tests.", model="anthropic/claude-sonnet-5-5", project=p.root, cap_usd=1.0, on_event=events.append)
    assert res["status"] == "completed"
    assert res["turns"] == 2
    assert res["tool_calls"] == 1
    assert res["text"] == "Checked the blind tests list."
    assert res["spend"]["calls"] == 2
    # Second request must carry the multimodal tool_result with the base64 image block, and prompt-cache markers.
    assert seen_requests[0]["system"][0]["cache_control"] == {"type": "ephemeral"}
    assert seen_requests[0]["tools"][-1]["cache_control"] == {"type": "ephemeral"}
    tool_msg = seen_requests[1]["messages"][-1]["content"][0]
    assert tool_msg["type"] == "tool_result" and tool_msg["tool_use_id"] == "tu_1"
    assert [b["type"] for b in tool_msg["content"]] == ["text", "image"]
    assert p.path("RESEARCH.md").exists()


def test_agent_openai_tool_loop_and_spend_cap_stop(tmp_path, monkeypatch):
    spend.reset_session()
    p = _make_project(tmp_path / "proj-oai")
    keys = tmp_path / "keys.json"
    keys.write_text(json.dumps({"openai_api_key": "sk-openai-test"}))
    monkeypatch.setenv("DIGHOUSE_KEYS", str(keys))
    monkeypatch.delenv("DIGHOUSE_SPEND_CAP_USD", raising=False)

    monkeypatch.setattr(agent, "execute_tool", lambda name, args: ([{"type": "text", "text": "ok"}, {"type": "image", "media_type": "image/png", "data": "BBBB"}], False))

    seen = []

    def handle(request: httpx.Request) -> httpx.Response:
        seen.append(json.loads(request.content))
        if len(seen) == 1:
            return httpx.Response(200, json={
                "output": [{"type": "function_call", "call_id": "call_1", "name": "list_tests", "arguments": "{}"}],
                "usage": {"input_tokens": 1000, "output_tokens": 100},
            })
        return httpx.Response(200, json={
            "output_text": "Done on OpenAI.",
            "output": [{"type": "message", "content": [{"type": "output_text", "text": "Done on OpenAI."}]}],
            "usage": {"input_tokens": 1500, "output_tokens": 80},
        })

    monkeypatch.setattr(agent, "_agent_client", httpx.Client(transport=httpx.MockTransport(handle)))
    res = agent.run("Check tests.", model="openai/gpt-6.1-terra", project=p.root, cap_usd=1.0)
    assert res["status"] == "completed" and res["text"] == "Done on OpenAI."
    # Verify OpenAI second turn got function_call_output AND the image message.
    types = [item.get("type") or item.get("role") for item in seen[1]["input"]]
    assert "function_call_output" in types
    assert seen[1]["input"][-1]["content"][1]["type"] == "input_image"

    # Now set a tiny cap below already-recorded spend and verify immediate clean stop before any HTTP call.
    res2 = agent.run("Continue.", model="openai/gpt-6.1-terra", project=p.root, cap_usd=0.0001)
    assert res2["status"] == "spend_cap"
    assert len(seen) == 2


def test_agent_local_loop_costs_zero(monkeypatch):
    spend.reset_session()
    monkeypatch.setenv("DIGHOUSE_LOCAL_URL", "http://127.0.0.1:11434/v1")

    def handle(_request: httpx.Request) -> httpx.Response:
        return httpx.Response(200, json={
            "choices": [{"message": {"role": "assistant", "content": "Local answer."}}],
            "usage": {"prompt_tokens": 500, "completion_tokens": 50},
        })

    monkeypatch.setattr(agent, "_agent_client", httpx.Client(transport=httpx.MockTransport(handle)))
    res = agent.run("Say hi.", model="local/qwen2.5-vl", cap_usd=0.0001)
    assert res["status"] == "completed" and res["text"] == "Local answer."
    assert res["spend"]["usd"] == 0.0


def test_measure_api_cost_dry_run():
    script = Path(__file__).parent.parent / "scripts" / "measure_api_cost.py"
    run = subprocess.run([sys.executable, str(script), "--dry-run", "--model", "openai/gpt-6.1-terra"], capture_output=True, text=True)
    assert run.returncode == 0, run.stderr
    assert "Dry run ready: 4 synthetic tiles" in run.stdout


def test_cached_token_accounting_and_prompt_caching_headers(tmp_path, monkeypatch):
    spend.reset_session()
    # Anthropic cached read costs 0.1x input rate ($0.30/1M vs $3.00/1M on Sonnet 5.5).
    ant_usage = {"usage": {"input_tokens": 1000, "cache_read_input_tokens": 10_000, "cache_creation_input_tokens": 2000, "output_tokens": 100}}
    in_tok, out_tok, c_read, c_write = spend.extract_usage(ant_usage)
    assert (in_tok, out_tok, c_read, c_write) == (1000, 100, 10_000, 2000)
    expected = (1000 * 3.0 + 10_000 * 0.3 + 2000 * 3.75 + 100 * 15.0) / 1_000_000.0
    assert spend.cost_usd("anthropic/claude-sonnet-5-5", in_tok, out_tok, c_read, c_write) == pytest.approx(expected)

    # OpenAI Responses API includes cached_tokens inside input_tokens.
    oai_usage = {"usage": {"input_tokens": 10_000, "output_tokens": 200, "input_tokens_details": {"cached_tokens": 8000}}}
    assert spend.extract_usage(oai_usage) == (2000, 200, 8000, 0)

    # Verify triage.py puts FEATURES.md into Anthropic's cached system block.
    p = _make_project(tmp_path / "proj-cache")
    keys = tmp_path / "keys.json"
    keys.write_text(json.dumps({"anthropic_api_key": "sk-ant-cache"}))
    monkeypatch.setenv("DIGHOUSE_KEYS", str(keys))
    seen = []

    def handle(request: httpx.Request) -> httpx.Response:
        seen.append(json.loads(request.content))
        return httpx.Response(200, json={
            "content": [{"type": "text", "text": '{"verdict": "possible", "note": "Mound.", "spots": []}'}],
            "usage": {"input_tokens": 500, "cache_read_input_tokens": 4000, "output_tokens": 40},
        })

    monkeypatch.setattr(review, "_client", httpx.Client(transport=httpx.MockTransport(handle)))
    triage.sort_tiles(str(p.root), model="anthropic/claude-haiku-5-5", at_once=1, limit=1)
    assert seen and seen[0]["system"][0]["cache_control"] == {"type": "ephemeral"}
    assert "FEATURE GUIDE" in seen[0]["system"][0]["text"]


def test_post_with_retry_recovers_from_429_and_503():
    attempts = 0
    slept = []

    def handle(_request: httpx.Request) -> httpx.Response:
        nonlocal attempts
        attempts += 1
        if attempts == 1:
            return httpx.Response(429, headers={"Retry-After": "1"}, json={"error": {"message": "Rate limit"}})
        if attempts == 2:
            return httpx.Response(503, json={"error": {"message": "Overloaded"}})
        return httpx.Response(200, json={"ok": True})

    client = httpx.Client(transport=httpx.MockTransport(handle))
    resp = review.post_with_retry(client, "https://api.openai.com/v1/responses", headers={}, payload={}, sleep_fn=slept.append)
    assert resp.status_code == 200 and attempts == 3
    assert slept == [1.0, 2.0]


def test_local_server_from_keys_json_and_blocks_opencodex_port(tmp_path, monkeypatch):
    keys = tmp_path / "keys.json"
    monkeypatch.setenv("DIGHOUSE_KEYS", str(keys))
    for var in ("OPENAI_API_KEY", "ANTHROPIC_API_KEY", "DIGHOUSE_LOCAL_URL", "DIGHOUSE_LOCAL_MODEL", "DIGHOUSE_SORT_MODEL"):
        monkeypatch.delenv(var, raising=False)

    keys.write_text(json.dumps({"local_base_url": "http://127.0.0.1:11434/v1", "local_model": "qwen2.5-vl"}))
    assert review.local_base_url() == "http://127.0.0.1:11434/v1"
    assert review.default_sort_model() == "local/qwen2.5-vl"

    keys.write_text(json.dumps({"local_base_url": "http://127.0.0.1:10100/v1", "local_model": "primary/gpt-6.1-terra"}))
    with pytest.raises(RuntimeError, match="10100"):
        review.local_base_url()

