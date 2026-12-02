using System.Net.Http.Headers;
using Microsoft.AspNetCore.Http;

public class BearerTokenForwardingHandler(IHttpContextAccessor httpContextAccessor) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var authHeader = httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (!string.IsNullOrWhiteSpace(authHeader) &&
            AuthenticationHeaderValue.TryParse(authHeader, out var parsed))
        {
            request.Headers.Authorization = parsed;
        }

        return base.SendAsync(request, cancellationToken);
    }
}
