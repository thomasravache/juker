using Microsoft.AspNetCore.Http.Features;

namespace Juker.IntegrationTests.Host;

/// <summary>Diz ao ASP.NET que a requisição tem corpo; o <c>TestServer.SendAsync</c> não diz sozinho.</summary>
internal sealed class RequestWithBody : IHttpRequestBodyDetectionFeature
{
    public bool CanHaveBody => true;
}
