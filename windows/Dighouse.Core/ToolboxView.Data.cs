// Written by scripts/port_swift_data.py from app/Sources/Dighouse/ToolboxView.swift. Do not edit it here:
// change the list in the Swift file, run the script, and commit both.

namespace Dighouse;

public static partial class ToolboxArt
{
    public static readonly Spot[][] Tiles = [
        [new Spot(Id: "r000c000", Wide: 500, Verdict: "built", Note: "Corner of a large terraced platform mound. Also a modern path and track, and a natural channel across the top."),
         new Spot(Id: "r000c001", Wide: 500, Verdict: "built", Note: "North face of the mound: flat rectangular summit and gullied slopes. A small round mound at lower right."),
         new Spot(Id: "r000c002", Wide: 175, Verdict: "nothing", Note: "Plough striping only. The black strip is outside the survey, which is not the same as empty ground.")],
        [new Spot(Id: "r001c000", Wide: 500, Verdict: "built", Note: "West side of the mound and its lower terrace. A modern road runs along the bottom."),
         new Spot(Id: "r001c001", Wide: 500, Verdict: "built", Note: "South part of the mound: the broad first terrace, and a dotted line up the centre that looks like modern stairs."),
         new Spot(Id: "r001c002", Wide: 175, Verdict: "possible", Note: "A broad low rise with no clear edges. A modern path and road cross it.")],
    ];

    public static readonly (string Title, string By, bool Free)[] Papers = [
        ("Building Monks Mound, Cahokia, Illinois, A.D. 800–1400", "T. M. Schilling · 2012", false),
        ("Cahokia or Monks Mound Not of Artificial Origin", "A. R. Crook · 1914", true),
        ("Cahokia or Monk's Mound", "Cyrus Thomas · 1907", false),
        ("Antiquities of Cahokia, or Monks' Mound, in Madison County, Illinois", "William McAdams · 1883", true),
    ];

    public static readonly (string Title, string By, bool Free)[] Records = [("11Ms136", "Site · Illinois Site Files · Madison County", true), ("11Ms99", "Site · Illinois Site Files · Madison County", true),
                                   ("11S1232", "Site · Illinois Site Files · Saint Clair County", true), ("11Ms1672", "Site · Illinois Site Files · Madison County", true)];

    public static readonly (string Title, string Text)[] RecordLines = [
        ("In the ground", "27.6 m high"),
        ("Second opinion", "Claude Sonnet 5.5 agrees"),
        ("Open maps", "Paths and stairs on it; already mapped"),
        ("Decided by a person", "“This is Monks Mound at Cahokia Mounds State Historic Site.”"),
    ];

    public static readonly (string Id, string Name)[] Layers = [("us", "United States"), ("national", "National ground models"),
                                                         ("surveys", "Surveys flown for archaeology"), ("sonar", "Sonar, the seafloor"), ("ancient", "Ancient places on record")];
}
