// Written by scripts/port_swift_data.py from app/Sources/Dighouse/Tutorial.swift. Do not edit it here:
// change the list in the Swift file, run the script, and commit both.

namespace Dighouse;

public static partial class Tutorial
{
    /// Serpent Mound, in an area small enough to fetch in a minute and screen in four tiles.
    public static readonly StartingPoint Point = new StartingPoint(
        Id: "tutorial", Kind: StartingPoint.Kinds.Learn, Title: "Serpent Mound", Place: "Ohio, United States", About: "", Source: "USGS 3DEP",
        Name: "First project: Serpent Mound",
        Question: "How clearly does the serpent show in the bare ground, and is it already published?",
        Box: ["-83.43193", "39.02385", "-83.42847", "39.02655"]);
}
