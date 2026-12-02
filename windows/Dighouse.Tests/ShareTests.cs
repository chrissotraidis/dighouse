namespace Dighouse.Tests;

public class ShareTests
{
    [Fact]
    public void AProjectsZipLeavesOutItsLocationsItsDownloadsAndThePicturesHeldBack()
    {
        using var home = new Home();
        var root = Path.Combine(home.Folder, "north-field");
        foreach (var file in new[] { "PROJECT.md", "RESEARCH.md", @"candidates\C-001.md", @"candidates\img\C-001-relief.jpg", @"candidates\img\C-002-relief.jpg",
                                     @"private\state\project.json", @"data\ground.tif", @"notes\log.md" })
            home.File(Path.Combine("north-field", file), "x");
        var zip = Path.Combine(home.Folder, "north-field.zip");
        AppState.Zip(root, "north-field", zip, new HashSet<string> { "C-002" });
        using var archive = System.IO.Compression.ZipFile.OpenRead(zip);
        var names = archive.Entries.Select(e => e.FullName).Order(StringComparer.Ordinal).ToList();
        string[] kept = ["north-field/PROJECT.md", "north-field/RESEARCH.md", "north-field/candidates/C-001.md", "north-field/candidates/img/C-001-relief.jpg", "north-field/notes/log.md"];
        Assert.Equal(kept.Order(StringComparer.Ordinal), names);
    }
}
