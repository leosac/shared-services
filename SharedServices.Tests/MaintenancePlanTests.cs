using Leosac.SharedServices;
using System.IO;

namespace Leosac.SharedServices.Tests;

[TestClass]
public class MaintenancePlanTests
{
    private const string DeviceUuid = "maintenance-plan-test-device";

    private sealed class StubMaintenancePlan : MaintenancePlan
    {
        public Queue<string> Responses { get; } = new();
        public List<string> Requests { get; } = new();

        protected override string QueryDataResponse(string url)
        {
            Requests.Add(url);
            return Responses.Dequeue();
        }

        protected override string? GetDeviceUuid() => DeviceUuid;
    }

    [TestCleanup]
    public void CleanupStaticState()
    {
        MaintenancePlan.ConfigDirectory = null;
        MaintenancePlan.AllowedProductCodes = null;
        AppSettings.ConfigDirectory = null;
    }

    [TestMethod]
    [DataRow(1, "145778E173DDF90CD02B71CD678DBBB3D0203BD6FF53071F13E5CB1C325BB7C5")]
    [DataRow(2, "145778E173DDF90CD02B71CD678DBBB3D0203BD6FF53071F13E5CB1C325BB7C5")]
    [DataRow(3, "145778E173DDF90CD02B71CD678DBBB34C96678B11F633C7B1B57157DDAD5F2B")]
    [DataRow(4, "145778E173DDF90CD02B71CD678DBBB3F6F274BB7262DE28B9447B16651C1576")]
    public void ComputeCodeAndParseCode_RoundTripSupportedVersions(int version, string legacyCode)
    {
        const string licenseKey = "PROD-123";
        var expiration = new DateTime(2035, 6, 7);
        var source = new MaintenancePlan
        {
            LicenseKey = licenseKey,
            ExpirationDate = expiration,
            Limit = 8,
            Credits = 3
        };

        var code = source.ComputeCode(version, DeviceUuid);
        var parsed = new MaintenancePlan { Version = version, LicenseKey = licenseKey };

        Assert.AreEqual(legacyCode, code);
        Assert.IsTrue(parsed.ParseCode(DeviceUuid, legacyCode));
        Assert.AreEqual(expiration, parsed.ExpirationDate);
        Assert.AreEqual(legacyCode, parsed.Code);
        Assert.AreEqual(version >= 3 ? 8 : null, parsed.Limit);
        Assert.AreEqual(version >= 4 ? 3 : null, parsed.Credits);
    }

    [TestMethod]
    public void ComputeCode_WithoutLicenseKeyReturnsNull()
    {
        var plan = new MaintenancePlan();

        Assert.IsNull(plan.ComputeCode(4, DeviceUuid));
    }

    [TestMethod]
    public void ParseCode_WithEmptyCodeReturnsFalse()
    {
        var plan = new MaintenancePlan { Version = 4, LicenseKey = "PROD-123" };

        Assert.IsFalse(plan.ParseCode(DeviceUuid, string.Empty));
        Assert.IsFalse(plan.ParseCode(DeviceUuid, null));
    }

    [TestMethod]
    public void ParseCode_WithDifferentLicenseKeyClearsLicenseAndReturnsFalse()
    {
        var source = new MaintenancePlan { LicenseKey = "PROD-123" };
        var code = source.ComputeCode(4, DeviceUuid);
        var parsed = new MaintenancePlan { Version = 4, LicenseKey = "OTHER-123" };

        Assert.IsFalse(parsed.ParseCode(DeviceUuid, code));
        Assert.IsNull(parsed.LicenseKey);
    }

    [TestMethod]
    public void ParseCode_WithDisallowedProductCodeClearsLicenseAndReturnsFalse()
    {
        var source = new MaintenancePlan { LicenseKey = "PROD-123" };
        var code = source.ComputeCode(4, DeviceUuid);
        var parsed = new MaintenancePlan { Version = 4, LicenseKey = "PROD-123" };
        MaintenancePlan.AllowedProductCodes = ["OTHER"];

        try
        {
            Assert.IsFalse(parsed.ParseCode(DeviceUuid, code));
            Assert.IsNull(parsed.LicenseKey);
        }
        finally
        {
            MaintenancePlan.AllowedProductCodes = null;
        }
    }

    [TestMethod]
    public void ParseCode_WithMalformedHexThrowsFormatException()
    {
        var plan = new MaintenancePlan { Version = 4, LicenseKey = "PROD-123" };

        Assert.ThrowsExactly<FormatException>(() => plan.ParseCode(DeviceUuid, "not-hex"));
    }

    [TestMethod]
    public void IsActivePlan_RequiresLicenseAndUnexpiredDate()
    {
        var plan = new MaintenancePlan();
        Assert.IsFalse(plan.IsActivePlan());

        plan.LicenseKey = "PROD-123";
        Assert.IsTrue(plan.IsActivePlan());

        plan.ExpirationDate = DateTime.Now.AddDays(1);
        Assert.IsTrue(plan.IsActivePlan());

        plan.ExpirationDate = DateTime.Now.AddDays(-1);
        Assert.IsFalse(plan.IsActivePlan());
    }

    [TestMethod]
    public void GetProductCodeAndUrls_ReturnExpectedValues()
    {
        var plan = new MaintenancePlan { LicenseKey = "PROD-123" };

        Assert.AreEqual("PROD", plan.GetProductCode());
        Assert.AreEqual("PROD", MaintenancePlan.GetProductCode("PROD-123"));
        Assert.AreEqual("UNSEGMENTED", MaintenancePlan.GetProductCode("UNSEGMENTED"));
        Assert.IsNull(MaintenancePlan.GetProductCode(null));
        Assert.IsNull(MaintenancePlan.GetProductCode(string.Empty));
        Assert.AreEqual("https://leosac.com//show-plan?serial_key=KEY", MaintenancePlan.GetPlanUrl("KEY"));
        Assert.AreEqual("https://leosac.com/register-plan?serial_key=KEY&instance=UUID", MaintenancePlan.GetOfflineRegistrationUrl("KEY", "UUID"));
        Assert.AreEqual("https://leosac.com/register-plan?instance=UUID", MaintenancePlan.GetOfflineRegistrationUrl(null, "UUID"));
        Assert.AreEqual("https://leosac.com/register-plan?", MaintenancePlan.GetOfflineRegistrationUrl(null, null));
    }

    [TestMethod]
    public void OnPlanUpdated_RaisesEventWithPlanAsSender()
    {
        var plan = new MaintenancePlan();
        object? sender = null;
        EventArgs? eventArgs = null;
        plan.PlanUpdated += (source, args) => (sender, eventArgs) = (source, args);

        plan.OnPlanUpdated();

        Assert.AreSame(plan, sender);
        Assert.IsNotNull(eventArgs);
    }

    [TestMethod]
    public void SaveToFile_RaisesPlanUpdatedAfterSuccessfulSave()
    {
        var directory = CreateTempDirectory();
        MaintenancePlan.ConfigDirectory = directory;
        var plan = new MaintenancePlan();
        var updates = 0;
        plan.PlanUpdated += (_, _) => updates++;

        try
        {
            Assert.IsTrue(plan.SaveToFile());
            Assert.AreEqual(1, updates);
            Assert.IsTrue(File.Exists(Path.Combine(directory, "MaintenancePlan.json")));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [TestMethod]
    public void SaveToFile_DoesNotRaisePlanUpdatedWhenSaveFails()
    {
        var directory = CreateTempDirectory();
        var blockedFile = Path.Combine(directory, "MaintenancePlan.json");
        Directory.CreateDirectory(blockedFile);
        MaintenancePlan.ConfigDirectory = directory;
        var plan = new MaintenancePlan();
        var updates = 0;
        plan.PlanUpdated += (_, _) => updates++;

        try
        {
            Assert.IsFalse(plan.SaveToFile());
            Assert.AreEqual(0, updates);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [TestMethod]
    public void GetSingletonInstance_CachesAndReloadsWhenForced()
    {
        var directory = CreateTempDirectory();
        MaintenancePlan.ConfigDirectory = directory;

        try
        {
            var first = MaintenancePlan.GetSingletonInstance(true);
            first.LicenseKey = "PROD-123";
            Assert.IsTrue(first.SaveToFile());

            Assert.AreSame(first, MaintenancePlan.GetSingletonInstance());
            var reloaded = MaintenancePlan.GetSingletonInstance(true);

            Assert.AreNotSame(first, reloaded);
            Assert.AreEqual("PROD-123", reloaded.LicenseKey);
            Assert.AreSame(reloaded, MaintenancePlan.GetSingletonInstance());
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [TestMethod]
    public void RegisterPlan_RejectsMissingKeyAndDisallowedProduct()
    {
        var plan = new StubMaintenancePlan();
        MaintenancePlan.AllowedProductCodes = ["ALLOWED"];

        Assert.AreEqual("License/Plan key is required.", Assert.ThrowsExactly<MaintenanceException>(() => plan.RegisterPlan(string.Empty)).Message);
        Assert.AreEqual("The key is not expected for this product.", Assert.ThrowsExactly<MaintenanceException>(() => plan.RegisterPlan("OTHER-123")).Message);
        Assert.AreEqual(0, plan.Requests.Count);
    }

    [TestMethod]
    public void RegisterPlan_UsesResponsesAndSavesActivatedPlan()
    {
        var directory = CreateTempDirectory();
        MaintenancePlan.ConfigDirectory = directory;
        MaintenancePlan.AllowedProductCodes = ["PROD"];
        var plan = new StubMaintenancePlan();
        plan.Responses.Enqueue("{\"success\":true,\"data\":{\"expire_date\":\"2035-06-07\",\"limit\":8,\"credits\":3}}");
        plan.Responses.Enqueue("{\"success\":false,\"data\":{\"code\":\"instance_already_activated\",\"message\":\"Already active\"}}");
        var updates = 0;
        plan.PlanUpdated += (_, _) => updates++;

        try
        {
            plan.RegisterPlan("PROD-123", "person@example.com");

            Assert.AreEqual(2, plan.Requests.Count);
            StringAssert.Contains(plan.Requests[0], "request=check");
            StringAssert.Contains(plan.Requests[1], "request=activate");
            StringAssert.Contains(plan.Requests[1], "email=person%40example.com");
            Assert.AreEqual(4, plan.Version);
            Assert.AreEqual("PROD-123", plan.LicenseKey);
            Assert.AreEqual(new DateTime(2035, 6, 7), plan.ExpirationDate);
            Assert.AreEqual(8, plan.Limit);
            Assert.AreEqual(3, plan.Credits);
            Assert.IsNotNull(plan.Code);
            Assert.IsTrue(plan.ParseCode(DeviceUuid, plan.Code));
            Assert.AreEqual(1, updates);
            Assert.IsTrue(File.Exists(Path.Combine(directory, "MaintenancePlan.json")));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [TestMethod]
    public void RegisterPlan_WithServerErrorThrowsMaintenanceException()
    {
        var plan = new StubMaintenancePlan();
        plan.Responses.Enqueue("{\"success\":false,\"data\":{\"error\":\"invalid key\"}}");

        var exception = Assert.ThrowsExactly<MaintenanceException>(() => plan.RegisterPlan("PROD-123"));

        Assert.AreEqual("The request failed with error: invalid key", exception.Message);
        Assert.AreEqual(1, plan.Requests.Count);
    }

    [TestMethod]
    public void RegisterPlan_WithEmptyResponseThrowsMaintenanceException()
    {
        var plan = new StubMaintenancePlan();
        plan.Responses.Enqueue(string.Empty);

        var exception = Assert.ThrowsExactly<MaintenanceException>(() => plan.RegisterPlan("PROD-123"));

        Assert.AreEqual("The request failed without details.", exception.Message);
    }

    [TestMethod]
    public void RegisterPlan_WithInvalidVerificationCodeRestoresPreviousLicense()
    {
        var plan = new StubMaintenancePlan { LicenseKey = "ORIGINAL-KEY" };

        Assert.ThrowsExactly<FormatException>(() => plan.RegisterPlan("PROD-123", null, "not-hex"));

        Assert.AreEqual("ORIGINAL-KEY", plan.LicenseKey);
        Assert.AreEqual(4, plan.Version);
    }

    [TestMethod]
    public void RegisterPlan_WithValidVerificationCodeSavesPlan()
    {
        var directory = CreateTempDirectory();
        MaintenancePlan.ConfigDirectory = directory;
        MaintenancePlan.AllowedProductCodes = ["PROD"];
        var source = new StubMaintenancePlan { LicenseKey = "PROD-123", ExpirationDate = new DateTime(2035, 6, 7), Limit = 8, Credits = 3 };
        var code = source.ComputeCode();
        var plan = new StubMaintenancePlan();

        try
        {
            plan.RegisterPlan("PROD-123", null, code);

            Assert.AreEqual("PROD-123", plan.LicenseKey);
            Assert.AreEqual(new DateTime(2035, 6, 7), plan.ExpirationDate);
            Assert.AreEqual(8, plan.Limit);
            Assert.AreEqual(3, plan.Credits);
            Assert.AreEqual(code, plan.Code);
            Assert.IsTrue(File.Exists(Path.Combine(directory, "MaintenancePlan.json")));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [TestMethod]
    public void GetUuid_ReturnsNullWhenInstallationIdIsEmpty()
    {
        var directory = CreateTempDirectory();
        AppSettings.ConfigDirectory = directory;
        var settings = AppSettings.GetSingletonInstance(true);
        settings.InstallationId = string.Empty;
        Assert.IsTrue(settings.SaveToFile());

        try
        {
            Assert.IsNull(MaintenancePlan.GetUUID());
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static string CreateTempDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }
}
