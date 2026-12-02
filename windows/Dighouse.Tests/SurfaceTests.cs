namespace Dighouse.Tests;

public class SurfaceTests
{
    [Fact]
    public void ASliceThroughTheGroundTakesTheSixtyMetresAroundTheFind()
    {
        using var home = new Home();
        // A made-up 120 m square of 13 by 13 cells, rising one metre a cell from west to east, the find in the middle.
        var z = string.Join(",", Enumerable.Range(0, 13 * 13).Select(k => (k % 13).ToString()));
        var file = home.File("surface.json", $$"""{"cells": [13, 13], "width_m": 120, "height_m": 120, "find": [0.5, 0.5], "z": [{{z}}]}""");
        var surface = Surface.Load(file)!;
        var (values, length) = surface.Profile(northSouth: false);
        Assert.Equal(60, length, 6);
        Assert.Equal(7, values.Length);
        Assert.Equal(3, values[0]);
        Assert.Equal(9, values[^1]);
        // North to south the ground is level.
        Assert.All(surface.Profile(northSouth: true).values, h => Assert.Equal(6, h));
    }

    [Fact]
    public void AGridThatDoesNotAddUpIsNotRead()
    {
        using var home = new Home();
        Assert.Null(Surface.Load(home.File("bad.json", """{"cells": [3, 3], "z": [1, 2, 3]}""")));
        Assert.Null(Surface.Load(Path.Combine(home.Folder, "missing.json")));
    }
}
