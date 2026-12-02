// Written by scripts/port_swift_data.py from app/Sources/Dighouse/HomeView.swift. Do not edit it here:
// change the list in the Swift file, run the script, and commit both.

namespace Dighouse;

public static partial class StartingPoints
{
    public static readonly StartingPoint Own = new StartingPoint(
        Id: "own", Kind: StartingPoint.Kinds.Own, Title: "Your own area", Place: "Anywhere with open lidar",
        About: "Pick an area on the map and see which open surveys cover it.",
        Source: "", Name: "", Question: "", Box: ["", "", "", ""]);

    public static readonly StartingPoint[] All = [
        new StartingPoint(
            Id: "cahokia", Kind: StartingPoint.Kinds.Learn, Title: "Cahokia", Place: "Illinois, United States",
            About: "Monks Mound, the largest earthwork north of Mexico, with modern paths and stairs on it. A good first run.",
            Source: "USGS 3DEP", Name: "Cahokia",
            Question: "What built features show in the ground around Monks Mound, and are they already published?",
            Box: ["-90.0652", "38.6585", "-90.0592", "38.6628"]),
        new StartingPoint(
            Id: "newark", Kind: StartingPoint.Kinds.Learn, Title: "Newark Great Circle", Place: "Ohio, United States",
            About: "A Hopewell enclosure about 365 m across, inside a modern town. Tests telling an ancient bank from roads and house lots.",
            Source: "USGS 3DEP", Name: "Newark Great Circle",
            Question: "Which features around the Great Circle are ancient earthworks and which are modern?",
            Box: ["-82.4334", "40.0384", "-82.4266", "40.0440"]),
        new StartingPoint(
            Id: "serpent-mound", Kind: StartingPoint.Kinds.Learn, Title: "Serpent Mound", Place: "Ohio, United States",
            About: "An effigy mound about 411 m long on a wooded ridge above a creek. Shows how a low, winding bank reads in relief.",
            Source: "USGS 3DEP", Name: "Serpent Mound",
            Question: "How clearly does the effigy show in the ground returns, and what else is on the ridge?",
            Box: ["-83.4334", "39.0226", "-83.4270", "39.0278"]),
        new StartingPoint(
            Id: "mound-city", Kind: StartingPoint.Kinds.Learn, Title: "Mound City Group", Place: "Ohio, United States",
            About: "About two dozen Hopewell mounds inside a low earthen wall. Many small features in one tile.",
            Source: "USGS 3DEP", Name: "Mound City Group",
            Question: "How many mounds can be counted inside the enclosure, and does the count match the published plan?",
            Box: ["-83.0096", "39.3730", "-83.0032", "39.3782"]),
        new StartingPoint(
            Id: "moundville", Kind: StartingPoint.Kinds.Learn, Title: "Moundville", Place: "Alabama, United States",
            About: "Mississippian platform mounds set around a plaza, beside steep natural ravines. Built and natural shapes side by side.",
            Source: "USGS 3DEP", Name: "Moundville",
            Question: "Which raised features around the plaza are platform mounds, and which are natural?",
            Box: ["-87.6350", "33.0040", "-87.6270", "33.0110"]),
        new StartingPoint(
            Id: "etowah", Kind: StartingPoint.Kinds.Learn, Title: "Etowah Mounds", Place: "Georgia, United States",
            About: "Three platform mounds beside a river. The lidar here is sparser, so it shows what thin ground data looks like.",
            Source: "USGS 3DEP", Name: "Etowah Mounds",
            Question: "What can be read from sparse ground returns at Etowah, and what cannot?",
            Box: ["-84.8114", "34.1222", "-84.8046", "34.1278"]),
        new StartingPoint(
            Id: "poverty-point", Kind: StartingPoint.Kinds.Learn, Title: "Poverty Point", Place: "Louisiana, United States",
            About: "Concentric earthen ridges and mounds more than 3,000 years old, crossed by a modern road and field lines.",
            Source: "USGS 3DEP", Name: "Poverty Point",
            Question: "How much of the ridge system shows in the ground, and what has ploughing and the road removed?",
            Box: ["-91.4115", "32.6320", "-91.4035", "32.6390"]),
        new StartingPoint(
            Id: "lauske", Kind: StartingPoint.Kinds.Learn, Title: "Lauske ring fort", Place: "Saxony, Germany",
            About: "A ring fort on a wooded spur in Upper Lusatia, with two more nearby. Shows a rampart closing on itself in a 1 m ground model.",
            Source: "GeoSN", Name: "Lauske ring fort",
            Question: "Which ramparts and ditches show around the Lauske ring fort, and what else on the spur is built?",
            Box: ["14.6140", "51.1670", "14.6240", "51.1730"]),
        new StartingPoint(
            Id: "thunder-bay", Kind: StartingPoint.Kinds.Learn, Title: "Thunder Bay wreck", Place: "Lake Huron, United States",
            About: "A wreck on the lake bed in a marine sanctuary, from NOAA's sonar surveys. Shows a hull and the seafloor around it.",
            Source: "NOAA", Name: "Thunder Bay wreck",
            Question: "Which shapes on the lake bed here are wrecks or debris, and which are already charted?",
            Box: ["-83.1850", "45.0627", "-83.1773", "45.0672"]),
        new StartingPoint(
            Id: "yucatan", Kind: StartingPoint.Kinds.Search, Title: "Yucatán lowlands", Place: "Quintana Roo, Mexico",
            About: "A NASA G-LiHT strip over forest and limestone. A 2026 catalog lists structures detected in this data, so the work is checking each feature against it.",
            Source: "OpenTopography", Name: "Yucatan strip",
            Question: "Which built features show in this G-LiHT strip, and which are already in the published catalog?",
            Box: ["-88.9132", "19.6082", "-88.9085", "19.6128"]),
    ];

    /// One short line for each place, for the cards on Home.
    public static readonly Dictionary<string, string> Teaser = new() {
        ["cahokia"] = "Monks Mound, the largest earthwork north of Mexico.",
        ["newark"] = "A Hopewell circle 365 m across, inside a modern town.",
        ["serpent-mound"] = "A 411 m effigy mound winding along a wooded ridge.",
        ["mound-city"] = "Two dozen Hopewell mounds inside a low earthen wall.",
        ["moundville"] = "Platform mounds around a plaza, beside natural ravines.",
        ["etowah"] = "Three platform mounds by a river, in sparse lidar.",
        ["poverty-point"] = "Earthen ridges over 3,000 years old, crossed by a road.",
        ["lauske"] = "A ring fort on a wooded spur, its rampart closing on itself.",
        ["thunder-bay"] = "A wreck on the bed of Lake Huron, from NOAA sonar.",
        ["yucatan"] = "Forest over limestone, with a 2026 catalog to check against.",
    };
}
