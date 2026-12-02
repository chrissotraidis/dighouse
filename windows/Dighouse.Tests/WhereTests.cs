namespace Dighouse.Tests;

public class WhereTests
{
    [Fact]
    public void AProjectsGroundIsReadFromItsPrivateFolder()
    {
        using var home = new Home();
        var root = Path.Combine(home.Folder, "made-up");
        // Made-up numbers: two areas side by side, and the town a person asked for.
        home.File(@"made-up\private\state\terrains.json", """{"t1": {"lonlat": [10.0, 60.0, 10.02, 60.01]}, "t2": {"lonlat": [10.02, 60.0, 10.04, 60.01]}}""");
        home.File(@"made-up\private\state\near.json", """{"near": "Somewhere"}""");
        var place = Whereabouts.Read(root);
        Assert.Equal(2, place.Boxes.Count);
        Assert.Equal("Somewhere", place.Near);
        Assert.Equal("Norway", place.Region);
        Assert.Equal(10.02, place.Lon, 6);
        Assert.StartsWith("Norway · 2 areas · ", place.Words);
        Assert.EndsWith(" square km", place.Words);
    }

    [Fact]
    public void AProjectWithNoAreaSaysSo()
    {
        using var home = new Home();
        home.File(@"empty\private\state\project.json", """{"bbox": [0, 0, 0, 0]}""");
        var place = Whereabouts.Read(Path.Combine(home.Folder, "empty"));
        Assert.True(place.IsEmpty);
        Assert.Equal("No area set yet", place.Words);
    }

    [Fact]
    public void AUsgsSurveyNamesItsState()
    {
        Assert.Equal("Arizona", Whereabouts.UsState(["usgs:AZ_Yavapai_2_2021"]));
        Assert.Null(Whereabouts.UsState(["usgs:AZ_Yavapai_2_2021", "usgs:LA_Statewide_2017"]));
        Assert.Null(Whereabouts.UsState(["us:3dep-dem-1m"]));
    }

    [Fact]
    public void ACountrysOutlineGivesTheSmallMapItsFrame()
    {
        var frame = Reach.Frame(10.75, 59.91);
        Assert.NotNull(frame);
        Assert.True(frame.Value.Width > 20 && frame.Value.Height > 10);
        Assert.Null(Reach.Frame(-30, 40));
    }
}
