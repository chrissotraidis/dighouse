namespace Dighouse;

/// The words and pictures of the Toolbox's walk through one real search. The lists are in ToolboxView.Data.cs, copied
/// from ToolboxView.swift by scripts/port_swift_data.py.
public static partial class ToolboxArt
{
    /// One tile of the Cahokia run: its picture's name, its width in the picture's units, the verdict, and the agent's note.
    public sealed record Spot(string Id, double Wide, string Verdict, string Note);
}
