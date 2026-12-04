using System.Net;
using System.Web;

namespace BackendApi.Tests.Infrastructure;

// Replaces the GeoServer container: answers every WFS/WMS call with 200 and records the CQL filter that was sent.
public sealed class FakeGeoServerHandler : HttpMessageHandler
{
    public string? LastCqlFilter { get; private set; }

    public void Reset() => LastCqlFilter = null;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastCqlFilter = HttpUtility.ParseQueryString(request.RequestUri!.Query)["CQL_FILTER"];
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json")
        });
    }
}
