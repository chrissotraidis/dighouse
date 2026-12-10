"""Measure real official API token usage and dollar cost per tile and per km² (SAFE_LOOP S7).

Runs bulk tile screening (`triage.sort_tiles`) on a small synthetic lidar project (zero external lidar downloads)
against an official OpenAI or Anthropic API key with a tight spend cap (default $0.25) and reports exact input/output
tokens, USD cost per tile, and projected USD cost per km² (~25 tiles/km² at 200 m tiles).

Usage:
    OPENAI_API_KEY=sk-... uv run python scripts/measure_api_cost.py --model openai/gpt-6.1-terra
    ANTHROPIC_API_KEY=sk-ant-... uv run python scripts/measure_api_cost.py --model anthropic/claude-haiku-5-5
"""

from __future__ import annotations

import argparse
import os
import tempfile
from pathlib import Path

import numpy as np

from dighouse import ledger, review, spend, terrain as T, tiles, triage
from dighouse.project import Project


def _make_synthetic_project(root: Path) -> Project:
    """Build a small 400x400 m synthetic lidar project with one mound (4 tiles, ~0.16 km²)."""
    p = Project.create(root, "API cost check", "Measure real token usage per tile.", [0.0, 0.0, 0.004, 0.004])
    n = 400
    xs, ys = np.meshgrid(np.arange(n, dtype=np.float32), np.arange(n, dtype=np.float32))
    z = 100.0 + 0.01 * xs + 1.8 * np.exp(-((xs - 150) ** 2 + (ys - 150) ** 2) / (2 * 12.0 ** 2))
    tif = p.path("data", "terrain", "synthetic.tif")
    tif.parent.mkdir(parents=True, exist_ok=True)
    T.save_terrain(tif, z, np.zeros_like(z), np.zeros(z.shape, dtype=bool), 500000.0, 4400000.0, 1.0, 32617)
    terrains = {"T-001": {"id": "T-001", "dataset": "synthetic:cost-check", "file": p.rel(tif), "res": 1.0,
                          "area_km2": 0.16, "ground_per_m2": 2.0, "epsg": 32617,
                          "box": [500000.0, 4399600.0, 500400.0, 4400000.0]}}
    p.save("terrains", terrains)
    tiles.make_tiles(p, "T-001", tile_m=200.0, overlap_m=0.0)
    return p


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Measure real official API cost per tile and per km².")
    parser.add_argument("--model", default="openai/gpt-6.1-terra", help="Official API model id (low-cost models only).")
    parser.add_argument("--tiles", type=int, default=4, help="Number of tiles to screen (default 4).")
    parser.add_argument("--cap", type=float, default=0.25, help="Hard USD spend cap for this check (default $0.25).")
    parser.add_argument("--dry-run", action="store_true", help="Build the synthetic tiles and verify setup without calling an API.")
    args = parser.parse_args(argv)

    if "opus" in args.model.lower():
        raise SystemExit("Refusing Opus for a cost check (AGENTS.md: use a low-cost model).")

    os.environ["DIGHOUSE_SPEND_CAP_USD"] = f"{args.cap:.4f}"
    spend.reset_session()

    with tempfile.TemporaryDirectory(prefix="dighouse-cost-") as tmp:
        p = _make_synthetic_project(Path(tmp) / "cost-check")
        all_tiles = p.load("tiles", {})
        if args.dry_run:
            in_rate, out_rate = spend.price_for(args.model)
            print(f"Dry run ready: {len(all_tiles)} synthetic tiles built for {args.model} (${in_rate}/1M in, ${out_rate}/1M out, cap ${args.cap:.2f}).")
            return 0

        got = triage.sort_tiles(str(p.root), model=args.model, at_once=2, limit=args.tiles)
        triage_spend = spend.summary(p)
        looked = max(1, got["looked_at"])
        per_tile = triage_spend["usd"] / looked
        per_km2 = per_tile * 25.0

        # Also measure 1 second opinion on a synthetic find.
        first_tile = next(iter(all_tiles))
        meta = ledger.create(p, "Synthetic mound", first_tile, (0.001, 0.001), "Synthetic mound for cost check.", "cost-script", at=(0.5, 0.5))
        before = spend.summary(p)
        review.second_opinions(str(p.root), [meta["id"]], [(args.model, args.model)], at_once=1)
        after = spend.summary(p)
        opinion_usd = max(0.0, after["usd"] - before["usd"])

        print(f"Model:          {args.model}")
        print(f"Tiles screened: {got['looked_at']} ({len(got['failed'])} failed) in {got['seconds']} s")
        print(f"Triage tokens:  {triage_spend['input_tokens']} in / {triage_spend['output_tokens']} out")
        print(f"Triage cost:    ${triage_spend['usd']:.4f} total (${per_tile:.4f}/tile, ~${per_km2:.2f}/km² at 25 tiles/km²)")
        print(f"Second opinion: ${opinion_usd:.4f} per find")
        print(f"Total spent:    ${after['usd']:.4f} (cap ${args.cap:.2f})")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
