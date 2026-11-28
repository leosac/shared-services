using Leosac.SharedServices;

namespace Leosac.SharedServices.Tests;

[TestClass]
public class UpdateVersionTests
{
    [TestMethod]
    public void Constructor_UsesDefaultValues()
    {
        var version = new UpdateVersion();

        Assert.AreEqual("0.0.0", version.VersionString);
        Assert.AreEqual(string.Empty, version.Uri);
    }

    [TestMethod]
    public void SettingProperties_RaisesPropertyChanged()
    {
        var version = new UpdateVersion();
        var changed = new List<string?>();
        version.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        version.VersionString = "1.2.3";
        version.Uri = "https://example.test/update";

        CollectionAssert.AreEqual(new[] { nameof(UpdateVersion.VersionString), nameof(UpdateVersion.Uri) }, changed);
        Assert.AreEqual("1.2.3", version.VersionString);
        Assert.AreEqual("https://example.test/update", version.Uri);
    }
}
