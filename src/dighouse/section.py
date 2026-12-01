"""Cut a vertical slice through the points: is the feature in the ground, or in the trees?"""

from __future__ import annotations

import numpy as np
from PIL import Image, ImageDraw, ImageFont

from . import terrain as T
from . import national, sources
from .project import Project
from .sources import Points

W, H, MARGIN = 1200, 380, 48


def _font(size: int):
    """A clear font for the scale labels, so they read at the size the picture is shown."""
    for path in ("/System/Library/Fonts/SFNS.ttf", "/System/Library/Fonts/Helvetica.ttc",
                 "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", "C:/Windows/Fonts/arial.ttf"):
        try:
            return ImageFont.truetype(path, size)
        except OSError:
            continue
    return ImageFont.load_default(size=size)
GROUND_RGB, VEG_RGB, BG_RGB = (214, 168, 110), (86, 190, 96), (14, 16, 15)


def heights_from(p: Project, terrain_id: str) -> dict:
    """What a terrain's heights are measured from, worked out once and kept with the terrain.

    USGS publishes its 1 m ground model in metres above NAVD88. A USGS point survey does not say, so one spot of its
    ground is checked against that model, and NAVD88 is named only when the two agree within a metre."""
    meta = p.load("terrains", {})[terrain_id]
    if "heights" in meta:
        return meta["heights"]
    found = _work_out_heights(p, meta)
    if not found.pop("try_again", False):
        with p.change("terrains", {}) as terrains:
            terrains[terrain_id]["heights"] = found
    return found


def _work_out_heights(p: Project, meta: dict) -> dict:
    dataset = meta.get("dataset", "")
    if meta.get("seafloor"):
        return {"datum": "the chart datum", "how": "Depths below the chart datum, as the survey gives them."}
    if dataset == "us:3dep-dem-1m":
        return {"datum": "NAVD88", "how": "USGS publishes this ground model in metres above NAVD88."}
    if not dataset.startswith("usgs:"):
        return {"datum": None, "how": "The data does not say what its heights are measured from."}
    dtm, _, outside = T.load_terrain(p.path(meta["file"]))
    rows, cols = np.nonzero(np.isfinite(dtm) & ~outside)
    if not len(rows):
        return {"datum": None, "how": "The ground has no cell to check against USGS's ground model."}
    i = int(np.argmin((rows - dtm.shape[0] / 2) ** 2 + (cols - dtm.shape[1] / 2) ** 2))  # the cell nearest the middle
    x0, _, _, y1 = meta["box"]
    lon, lat = sources.to_lonlat(meta["epsg"], x0 + (cols[i] + 0.5) * meta["res"], y1 - (rows[i] + 0.5) * meta["res"])
    usgs = national.usgs_spot_height(float(lon), float(lat))
    if usgs is None:
        return {"datum": None, "how": "USGS could not be reached to check what the heights are measured from.", "try_again": True}
    difference = float(dtm[rows[i], cols[i]]) - usgs
    if abs(difference) <= 1.0:
        return {"datum": "NAVD88", "how": f"Checked against USGS's 1 m ground model, in metres above NAVD88: {difference:+.2f} m at one spot."}
    return {"datum": None, "how": f"USGS's 1 m ground model differs by {difference:+.2f} m at one spot, so no datum is named."}


def cut(p: Project, terrain_id: str, a: tuple[float, float], b: tuple[float, float],
        width_m: float = 4.0) -> tuple[Image.Image, dict, list[tuple]]:
    """Slice along the line a to b (projected metres). Returns the picture, the measurements, and the ground profile as
    rows of (distance along the line, ground height, ground returns), with no coordinates in them."""
    meta = p.load("terrains", {})[terrain_id]
    heights = heights_from(p, terrain_id)
    (ax, ay), (bx, by) = a, b
    length = float(np.hypot(bx - ax, by - ay))
    if length < 5:
        raise ValueError("The section line is shorter than 5 m.")
    ux, uy = (bx - ax) / length, (by - ay) / length
    if not meta.get("points") or not p.path(meta["points"]).exists():
        return _model_only(p, meta, ax, ay, ux, uy, length, heights)
    pts = Points.load(p.path(meta["points"]))
    dx, dy = pts.x - ax, pts.y - ay
    along, across = dx * ux + dy * uy, -dx * uy + dy * ux
    m = (along >= 0) & (along <= length) & (np.abs(across) <= width_m / 2)
    s, z, ground = along[m], pts.z[m].astype(float), pts.ground[m]
    if not meta["ground_classified"]:
        ground = np.ones(len(s), bool)

    # ground profile in 1 m steps, from ground returns where there are any, else from the model
    steps = np.arange(0.5, length, 1.0)
    profile = _sample_model(p, meta, ax + ux * steps, ay + uy * steps)[0]
    bins = np.clip(s[ground].astype(int), 0, len(steps) - 1)
    hits = np.bincount(bins, minlength=len(steps))
    sums = np.bincount(bins, weights=z[ground], minlength=len(steps))
    profile = np.where(hits > 0, sums / np.maximum(hits, 1), profile)

    ends = np.linspace(np.median(profile[:5]), np.median(profile[-5:]), len(steps))
    rise = profile - ends
    peak = int(np.argmax(rise))
    near_peak = (s[ground] >= steps[peak] - 5) & (s[ground] <= steps[peak] + 5)
    above = z[~ground] - np.interp(s[~ground], steps, profile)
    stats = {
        "length_m": round(length, 1),
        "ground_returns": int(ground.sum()),
        "other_returns": int((~ground).sum()),
        "ground_returns_per_m": round(float(ground.sum()) / length, 1),
        "ground_returns_within_5m_of_peak": int(near_peak.sum()),
        "feature_height_m": round(float(rise[peak]), 2),
        "peak_at_m": round(float(steps[peak]), 1),
        "canopy_height_m": round(float(np.percentile(above, 95)), 1) if len(above) > 20 else None,
        "has_vegetation_returns": bool((~ground).sum() > 20),
        **_heights(profile, 5, heights),
    }
    img, stats["heights_stretched"] = _draw(s, z, ground, length, heights_line=_heights_line(stats))
    rows = [(round(float(d), 1), round(float(h), 2), int(n)) for d, h, n in zip(steps, profile, hits)]
    return img, stats, rows


def _heights(profile: np.ndarray, end_cells: int, heights: dict) -> dict:
    """The ground's height at each end of the slice and at its highest, and what those heights are measured from."""
    return {"ground_at_start_m": round(float(np.median(profile[:end_cells])), 2),
            "ground_at_end_m": round(float(np.median(profile[-end_cells:])), 2),
            "highest_ground_m": round(float(np.max(profile)), 2),
            "heights_above": heights["datum"], "heights_how": heights["how"]}


def _heights_line(stats: dict) -> str:
    above = f"m above {stats['heights_above']}" if stats["heights_above"] else "m, datum not stated"
    return (f"ground {stats['ground_at_start_m']:.2f} {above} at the start, {stats['ground_at_end_m']:.2f} at the end, "
            f"{stats['highest_ground_m']:.2f} at the highest")


def _model_only(p: Project, meta: dict, ax: float, ay: float, ux: float, uy: float, length: float,
                heights: dict) -> tuple[Image.Image, dict, list[tuple]]:
    """A section through a ready-made ground model: the profile, with no points to show the canopy."""
    steps = np.arange(0.25, length, 0.5)
    profile, missing = _sample_model(p, meta, ax + ux * steps, ay + uy * steps)
    if (~missing).sum() >= 10:  # samples in a gap between survey lines are fill, not ground
        steps, profile = steps[~missing], profile[~missing]
    ends = np.linspace(np.median(profile[:10]), np.median(profile[-10:]), len(steps))
    rise = profile - ends
    peak = int(np.argmax(rise))
    stats = {"length_m": round(length, 1), "ground_returns": None, "other_returns": None, "ground_returns_per_m": None,
             "ground_returns_within_5m_of_peak": None, "feature_height_m": round(float(rise[peak]), 2),
             "peak_at_m": round(float(steps[peak]), 1), "canopy_height_m": None, "has_vegetation_returns": False,
             "from_ground_model_only": True, **_heights(profile, 10, heights)}
    legend = "seafloor, from a sonar survey" if meta.get("seafloor") else "ground model, no raw points"
    img, stats["heights_stretched"] = _draw(steps, profile, np.ones(len(steps), bool), length, legend, _heights_line(stats))
    return img, stats, [(round(float(d), 2), round(float(h), 2), None) for d, h in zip(steps, profile)]


def _sample_model(p: Project, meta: dict, xs: np.ndarray, ys: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    """Heights along the line, and which samples fall outside the survey."""
    dtm, _, outside = T.load_terrain(p.path(meta["file"]))
    x0, _, _, y1 = meta["box"]
    c = np.clip(((xs - x0) / meta["res"]).astype(int), 0, dtm.shape[1] - 1)
    r = np.clip(((y1 - ys) / meta["res"]).astype(int), 0, dtm.shape[0] - 1)
    return dtm[r, c].astype(float), outside[r, c].astype(bool)


def _draw(s: np.ndarray, z: np.ndarray, ground: np.ndarray, length: float, legend: str = "",
          heights_line: str = "") -> tuple[Image.Image, float | None]:
    """The slice as a picture, and how many times taller than lengths its heights are drawn (None with no points)."""
    img = np.zeros((H, W, 3), np.uint8)
    img[:] = BG_RGB
    stretch = None
    if len(z):
        z0, z1 = float(z.min()) - 1, float(z.max()) + 1
        stretch = round(((H - 2 * MARGIN) / (z1 - z0)) / ((W - 2 * MARGIN) / length), 1)
        px = (MARGIN + s / length * (W - 2 * MARGIN)).astype(int)
        py = (H - MARGIN - (z - z0) / (z1 - z0) * (H - 2 * MARGIN)).astype(int)
        for mask, rgb in ((~ground, VEG_RGB), (ground, GROUND_RGB)):  # ground drawn last, on top
            for ox in (0, 1):
                for oy in (0, 1):
                    img[np.clip(py[mask] + oy, 0, H - 1), np.clip(px[mask] + ox, 0, W - 1)] = rgb
    out = Image.fromarray(img)
    d = ImageDraw.Draw(out)
    font, small = _font(22), _font(18)
    ink, faint = (235, 232, 225), (150, 150, 145)
    bar_m = 10 if length < 80 else 20 if length < 250 else 50
    bar_px = bar_m / length * (W - 2 * MARGIN)
    d.line([(MARGIN, H - 18), (MARGIN + bar_px, H - 18)], fill=ink, width=3)
    d.text((MARGIN + bar_px + 10, H - 18), f"{bar_m} m", fill=ink, font=font, anchor="lm")
    if len(z):
        # The largest round height that fits in most of the picture, so its label stays on it.
        v_m = next((m for m in (10, 5, 2, 1, 0.5) if m <= 0.7 * (z1 - z0)), 0.5)
        v_px = v_m / (z1 - z0) * (H - 2 * MARGIN)
        d.line([(18, H - MARGIN), (18, H - MARGIN - v_px)], fill=ink, width=3)
        d.text((26, H - MARGIN - v_px), f"{v_m:g} m", fill=ink, font=font, anchor="lm")
    if len(z):
        # A person 1.70 m tall standing on the ground at the right end, to the slice's height scale.
        right = s > length * 0.9
        zr = float(np.median(z[ground & right])) if (ground & right).any() else float(z[-1])
        gx, gy = W - MARGIN - 24, H - MARGIN - (zr - z0) / (z1 - z0) * (H - 2 * MARGIN)
        h_px = max(14.0, 1.7 / (z1 - z0) * (H - 2 * MARGIN))
        head = max(3.0, h_px * 0.12)
        d.line([(gx, gy), (gx, gy - h_px + 2 * head)], fill=ink, width=3)
        d.ellipse([gx - head, gy - h_px, gx + head, gy - h_px + 2 * head], outline=ink, width=2)
        d.text((gx - head - 8, gy - h_px / 2), "1.70 m", fill=faint, font=small, anchor="rm")
    if legend:  # a ground model has one line, not points sorted into ground and trees
        d.text((W - MARGIN, 16), legend, fill=GROUND_RGB, font=small, anchor="ra")
    else:
        d.text((W - MARGIN, 16), "ground returns", fill=GROUND_RGB, font=small, anchor="ra")
        d.text((W - MARGIN - d.textlength("ground returns", font=small) - 24, 16), "trees and other returns", fill=VEG_RGB, font=small, anchor="ra")
    if heights_line:
        d.text((W - MARGIN, H - 18), heights_line + (f" · heights drawn ×{stretch:g}" if stretch else ""), fill=faint, font=small, anchor="rm")
    return out, stretch
