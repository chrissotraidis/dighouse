# Enhancements

Things to build into Dighouse, one line each. Add to it freely. When an item becomes a goal in a loop, link the loop. When it ships, move it to Done with the pull request.

## Seeing a find (planned in [SEE_LOOP.md](loops/SEE_LOOP.md))

- Closed hollows as a view of their own (sky view and openness down show them now), and ground points per m² as a picture rather than a number.
- Flights from different years: the Netherlands' older AHN (PDOK serves only the current one), and a check of "possibly modern" on known modern features.
- ADAF as a second detector: not in the download. Its model files are 5.5 GB under CC BY-SA 4.0 and it needs PyTorch, so it would be an optional add-on, and only if it finds more at Borre than the bulk look.

## Asked for earlier, not built

- The agent driving a browser of its own, for sources that refuse a program.
- A button that sends records to Notion.
- Borre's raw points from hoydedata.no, to build a ground model that shows more small mounds.
- Sweden's and Finland's lidar, once Chris makes the free accounts.
- Poland, Spain's national 2 m model, more German states, the UK's Admiralty surveys, NOAA's coastal lidar.
- Archaeoastronomy, with `horizon_profile` and `alignment_check`.
- A second field for open astronomy.

## After the Windows version: studying a place you know

From preparing the call with an archaeologist who ties pollen and radiocarbon profiles to old lake levels (2026-12-01). The study loop's own leftovers are in [STUDY_LOOP.md](loops/STUDY_LOOP.md), under Still to fix.

- One release with the study and demo work (slice heights, your points, Follow a height, export) for Mac and Windows together. The public 0.2.1 has none of it.
- A study project beside a search project. When the question is about a known place, the project page offers slices, heights and points as next steps, in place of "look at 25 tiles for shapes that look built". At Grimes Point the agent marked shoreline tiles "possible" because a search's verdicts were the only ones it had.
- Benches along a slice: find the flat stretches and give each one's height range, as the agent did by hand at Grimes Point, then match them across several slices.
- Save the edge of Follow a height as a line, and export it as GeoJSON to compare with mapped shorelines.
- Published heights on a stated datum: convert NGVD29 and other datums to NAVD88 with NOAA's VDatum, or say that it cannot, so a published lake stand and a lidar height are compared fairly.
- Your points in feet or metres, with a datum column, and the ground's height at each point beside the height given.
- Samples with an age: a column for age on your points, so a slice can show each sample by height and age.
- A slice as a figure for a report: PDF or SVG with its scale, stretch, datum and source, and no coordinates.
- Sharing a project between two people on different systems: the folder without `private/`, and the private part sent separately in a way they choose.
- Areas the size of a basin: today a project covers a few square km. A lake basin needs several surveys joined, or a first pass on USGS's 1 m model.
- Windows on ARM, once the Python packages install there, and a signed Windows download through SignPath after the first release.

## Rough edges seen

- Tile seams on the map.
- The literature reader could not open two papers on Lake Lahontan's levels at Grimes Point, so their datums went unchecked.
- The sidebar lists every old test chat, which buries the projects.
- The research record names the model "GPT-6" while the model picker says "primary / 6.1 Terra".

## Done

- The case on the find card: For and Against as a count, ranks A, B and C, a line of numbers, a north-to-south slice and a 1.70 m figure ([#137](https://github.com/chrissotraidis/dighouse/pull/137)).
- VAT, multi-scale relief and local dominance views, each with one line saying what it shows ([#138](https://github.com/chrissotraidis/dighouse/pull/138)).
- When did a find appear: `compare_flights` on two dated USGS flights ([#140](https://github.com/chrissotraidis/dighouse/pull/140)).
- Old maps beside the ground, with a divider ([#141](https://github.com/chrissotraidis/dighouse/pull/141)).
- A person marks a spot on the map and it gets the usual checks ([#142](https://github.com/chrissotraidis/dighouse/pull/142)).
- A find in 3D with stretched height and a 1.70 m post ([#143](https://github.com/chrissotraidis/dighouse/pull/143)).
- Find similar: tried and not built, it found fewer of Borre's mounds than the plain ranking; the numbers are in SEE_LOOP's log ([#143](https://github.com/chrissotraidis/dighouse/pull/143)).
- A divider between two flights on the Decide card, beside the change map; a slider that fades an old map over the ground; a ruler in the 3D view; a person drags a box on the Map and the agent looks closely at those tiles; a field for an OpenAlex key in Settings ([#147](https://github.com/chrissotraidis/dighouse/pull/147)).
- A notarized download (`app/scripts/release.sh` with a notary profile), and a first run tried in an empty home folder ([#146](https://github.com/chrissotraidis/dighouse/pull/146)).
