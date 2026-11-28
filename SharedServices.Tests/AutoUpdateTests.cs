using Leosac.SharedServices;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Leosac.SharedServices.Tests;

[TestClass]
public class AutoUpdateTests
{
    private sealed class ResponseHandler(string body) : HttpMessageHandler
    {
        public string? RequestUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri?.ToString();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body)
            });
        }
    }

    [TestMethod]
    public void Constructor_InitializesUpdateState()
    {
        var update = new AutoUpdate();

        Assert.IsFalse(update.HasUpdate);
        Assert.IsNull(update.UpdateVersion);
    }

    [TestMethod]
    public async Task CheckUpdate_WithNewerVersion_ReturnsTrueAndStoresVersion()
    {
        var responseHandler = new ResponseHandler("{\"VersionString\":\"999.0.0\",\"Uri\":\"\"}");
        using var client = new HttpClient(responseHandler);
        var update = new AutoUpdate(client);
        var propertyChanged = new List<string?>();
        update.PropertyChanged += (_, e) => propertyChanged.Add(e.PropertyName);

        var hasUpdate = await update.CheckUpdate("APP");

        Assert.IsTrue(hasUpdate);
        Assert.IsTrue(update.HasUpdate);
        Assert.AreEqual("999.0.0", update.UpdateVersion?.VersionString);
        Assert.AreEqual("https://download.leosac.com/APP/latestversion", responseHandler.RequestUri);
        CollectionAssert.Contains(propertyChanged, nameof(AutoUpdate.UpdateVersion));
        CollectionAssert.Contains(propertyChanged, nameof(AutoUpdate.HasUpdate));
    }

    [TestMethod]
    public async Task CheckUpdate_WithCurrentVersion_ReturnsFalse()
    {
        var currentVersion = AppSettings.GetFileVersionInfo()?.ProductVersion?.Split('+')[0];
        Assert.IsFalse(string.IsNullOrEmpty(currentVersion));
        var responseHandler = new ResponseHandler($"{{\"VersionString\":\"{currentVersion}\",\"Uri\":\"\"}}");
        using var client = new HttpClient(responseHandler);
        var update = new AutoUpdate(client);

        Assert.IsFalse(await update.CheckUpdate("APP"));
        Assert.IsFalse(update.HasUpdate);
    }

    [TestMethod]
    public async Task CheckUpdate_WithoutApplicationCode_ReturnsFalseWithoutRequest()
    {
        var responseHandler = new ResponseHandler("{}");
        using var client = new HttpClient(responseHandler);
        var update = new AutoUpdate(client) { HasUpdate = true };

        Assert.IsFalse(await update.CheckUpdate(null));
        Assert.IsFalse(update.HasUpdate);
        Assert.IsNull(responseHandler.RequestUri);
    }

    [TestMethod]
    public async Task CheckUpdate_WithInvalidJson_ReturnsFalse()
    {
        var responseHandler = new ResponseHandler("not-json");
        using var client = new HttpClient(responseHandler);
        var update = new AutoUpdate(client) { HasUpdate = true };

        Assert.IsFalse(await update.CheckUpdate("APP"));
        Assert.IsFalse(update.HasUpdate);
    }

    [TestMethod]
    public void DownloadUpdate_WithoutUri_DoesNotLaunchProcess()
    {
        var update = new AutoUpdate
        {
            UpdateVersion = new UpdateVersion { Uri = string.Empty }
        };

        update.DownloadUpdate();

        Assert.IsFalse(update.HasUpdate);
    }
}
