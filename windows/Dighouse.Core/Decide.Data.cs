// Written by scripts/port_swift_data.py from app/Sources/Dighouse/Decide.swift. Do not edit it here:
// change the list in the Swift file, run the script, and commit both.

namespace Dighouse;

public static partial class CloseViews
{
    /// Each view with one line saying what it shows. The last three are from the Relief Visualization Toolbox.
    public static readonly (string Style, string Title, string Shows)[] All = [
        ("composite", "Composite", "Shading and local relief together"),
        ("relief_small", "Local relief", "Rises and dips 5 to 15 m across"),
        ("sky_view", "Sky view", "Dark where little sky is seen: ditches and hollows"),
        ("hillshade", "Hillshade", "Lit from four directions"),
        ("positive_openness", "Openness up", "Bright on rises and edges"),
        ("negative_openness", "Openness down", "Bright in hollows and ditches"),
        ("vat", "VAT", "Four views blended; reads in most ground"),
        ("msrm", "Multi-scale relief", "Rises 2 to 20 m across, every size between"),
        ("local_dominance", "Local dominance", "Bright where ground stands over its surroundings: low mounds"),
    ];
}
