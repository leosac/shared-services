using Leosac.SharedServices;
using System.IO;

namespace Leosac.SharedServices.Tests;

[TestClass]
public class AppSettingsTests
{
    private string _configDirectory = null!;

    [TestInitialize]
    public void Initialize()
    {
        _configDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_configDirectory);
        AppSettings.ConfigDirectory = _configDirectory;
    }

    [TestCleanup]
    public void Cleanup()
    {
        AppSettings.ConfigDirectory = null;
        Directory.Delete(_configDirectory, true);
    }

    [TestMethod]
    public void Constructor_InitializesInstallationIdAndAutoUpdate()
    {
        var settings = new AppSettings();

        Assert.IsTrue(Guid.TryParse(settings.InstallationId, out _));
        Assert.IsTrue(settings.IsAutoUpdateEnabled);
    }

    [TestMethod]
    public void Properties_RaisePropertyChangedWhenValuesChange()
    {
        var settings = new AppSettings();
        var changed = new List<string?>();
        settings.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        settings.InstallationId = "installation-id";
        settings.IsAutoUpdateEnabled = false;

        CollectionAssert.AreEqual(new[] { nameof(AppSettings.InstallationId), nameof(AppSettings.IsAutoUpdateEnabled) }, changed);
    }

    [TestMethod]
    public void GetSingletonInstance_ReturnsCachedInstanceUntilForced()
    {
        var first = AppSettings.GetSingletonInstance(true);
        first.InstallationId = "persisted-installation-id";
        Assert.IsTrue(first.SaveToFile());

        var cached = AppSettings.GetSingletonInstance();
        var reloaded = AppSettings.GetSingletonInstance(true);

        Assert.AreSame(first, cached);
        Assert.AreNotSame(first, reloaded);
        Assert.AreEqual("persisted-installation-id", reloaded.InstallationId);
    }

    [TestMethod]
    public void GetFileVersionInfo_ReturnsEntryAssemblyVersion()
    {
        var versionInfo = AppSettings.GetFileVersionInfo();

        Assert.IsNotNull(versionInfo);
        Assert.IsFalse(string.IsNullOrEmpty(versionInfo.FileName));
    }
}
