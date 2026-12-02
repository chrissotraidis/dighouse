// Written by scripts/port_swift_data.py from app/Sources/Dighouse/BlindTest.swift. Do not edit it here:
// change the list in the Swift file, run the script, and commit both.

namespace Dighouse;

public static partial class TestSites
{
    public static readonly Site[] All = [
        new Site(Id: "mound-city", Title: "Mound City Group", Place: "Ohio, United States",
             About: "About two dozen Hopewell mounds inside an earthen wall.", Image: "mound-city", Tests: "round mounds and an enclosing wall"),
        new Site(Id: "angel-mounds", Title: "Angel Mounds", Place: "Indiana, United States",
             About: "Mississippian platform mounds beside the Ohio River.", Image: "angel-mounds", Tests: "large platform mounds"),
        new Site(Id: "serpent-mound", Title: "Serpent Mound", Place: "Ohio, United States",
             About: "An effigy mound about 411 m long, and burial mounds near it.", Image: "serpent-mound", Tests: "a long, low effigy"),
        new Site(Id: "cahokia", Title: "Cahokia", Place: "Illinois, United States",
             About: "Monks Mound, the largest earthwork north of Mexico.", Image: "cahokia", Tests: "big mounds among roads and fields"),
        new Site(Id: "maiden-castle", Title: "Maiden Castle", Place: "Dorset, England",
             About: "An Iron Age hillfort with rings of ramparts and two entrances.", Image: "maiden-castle", Tests: "ramparts and ditches"),
        new Site(Id: "borre", Title: "Borre", Place: "Vestfold, Norway",
             About: "A Viking Age cemetery of more than fifty burial mounds.", Image: "borre", Tests: "many small, low mounds, the hardest"),
        new Site(Id: "oberhaching", Title: "Oberhaching", Place: "Bavaria, Germany",
             About: "Late Iron Age square enclosures in woodland and at a field edge.", Image: "oberhaching", Tests: "square enclosures under trees"),
        new Site(Id: "lauske", Title: "Lauske ring forts", Place: "Saxony, Germany",
             About: "Three ring forts in Upper Lusatia, one on a wooded spur.", Image: "lauske", Tests: "ring forts on wooded ground"),
        new Site(Id: "puketapu", Title: "Puketapu Pā", Place: "Auckland, New Zealand",
             About: "A pā on a ridge, with ditches, terraces and storage pits.", Image: "puketapu", Tests: "terraces, ditches and pits"),
        new Site(Id: "thunder-bay-east", Title: "Thunder Bay wrecks", Place: "Lake Huron, United States",
             About: "Wrecks on the lake bed in a marine sanctuary, from NOAA's sonar surveys.", Image: "thunder-bay", Tests: "wrecks on the lake bed", Underwater: true),
    ];
}
