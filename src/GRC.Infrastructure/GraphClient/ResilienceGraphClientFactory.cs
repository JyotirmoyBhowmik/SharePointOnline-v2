using Microsoft.Graph;
using Microsoft.Extensions.Logging;
using Microsoft.Kiota.Abstractions;
using Microsoft.Kiota.Abstractions.Authentication;
using Polly;
using Polly.Retry;
using GRC.Infrastructure.Authentication;

namespace GRC.Infrastructure.GraphClient;

/// <summary>
/// Factory for creating Microsoft Graph clients with resilience policies
/// Implements retry logic for API throttling (HTTP 429)
/// </summary>
public class ResilienceGraphClientFactory
{
    private readonly CertificateAuthProvider _authProvider;
    private readonly ILogger<ResilienceGraphClientFactory> _logger;
    private readonly AsyncRetryPolicy<HttpResponseMessage> _retryPolicy;

    public ResilienceGraphClientFactory(CertificateAuthProvider authProvider, ILogger<ResilienceGraphClientFactory> logger)
    {
        _authProvider = authProvider;
        _logger = logger;

        // Define Polly retry policy for Graph API throttling
        _retryPolicy = Policy
            .HandleResult<HttpResponseMessage>(response => 
                response.StatusCode == System.Net.HttpStatusCode.TooManyRequests || // 429
                response.StatusCode == System.Net.HttpStatusCode.ServiceUnavailable) // 503
            .WaitAndRetryAsync(
                retryCount: 5,
                sleepDurationProvider: (retryAttempt, response, context) =>
                {
                    // Check for Retry-After header
                    if (response.Result.Headers.TryGetValues("Retry-After", out var retryAfterValues))
                    {
                        var retryAfter = retryAfterValues.FirstOrDefault();
                        if (int.TryParse(retryAfter, out var seconds))
                        {
                            // Add jitter to prevent thundering herd
                            var jitter = TimeSpan.FromMilliseconds(Random.Shared.Next(100, 1000));
                            return TimeSpan.FromSeconds(seconds) + jitter;
                        }
                    }

                    // Exponential backoff: 2, 4, 8, 16, 32 seconds
                    return TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)) + TimeSpan.FromMilliseconds(Random.Shared.Next(100, 1000));
                },
                onRetryAsync: (response, timeSpan, retryCount, context) =>
                {
                    _logger.LogWarning("Graph API throttling detected (HTTP {StatusCode}). Retry {RetryCount} after {Delay}s",
                        (int)response.Result.StatusCode, retryCount, timeSpan.TotalSeconds);
                    return Task.CompletedTask;
                });
    }

    /// <summary>
    /// Creates a GraphServiceClient with authentication and resilience
    /// </summary>
    public GraphServiceClient CreateClient()
    {
        var credential = _authProvider.GetCredential();

        var authenticationProvider = new BaseBearerTokenAuthenticationProvider(new TokenProvider(credential));

        var httpClient = new HttpClient(new RetryHandler(_retryPolicy));

        var graphClient = new GraphServiceClient(httpClient, authenticationProvider);

        _logger.LogInformation("GraphServiceClient created with resilience policies");

        return graphClient;
    }

    /// <summary>
    /// Token provider for Graph SDK using Azure.Identity credential
    /// </summary>
    private class TokenProvider : IAccessTokenProvider
    {
        private readonly Azure.Core.TokenCredential _credential;

        public TokenProvider(Azure.Core.TokenCredential credential)
        {
            _credential = credential;
        }

        public Task<string> GetAuthorizationTokenAsync(Uri uri, Dictionary<string, object>? additionalAuthenticationContext = null, CancellationToken cancellationToken = default)
        {
            return GetTokenAsync(cancellationToken);
        }

        public AllowedHostsValidator AllowedHostsValidator => new AllowedHostsValidator();

        private async Task<string> GetTokenAsync(CancellationToken cancellationToken)
        {
            var tokenRequestContext = new Azure.Core.TokenRequestContext(new[] { "https://graph.microsoft.com/.default" });
            var token = await _credential.GetTokenAsync(tokenRequestContext, cancellationToken);
            return token.Token;
        }
    }

    /// <summary>
    /// HTTP handler that applies Polly retry policy
    /// </summary>
    private class RetryHandler : DelegatingHandler
    {
        private readonly AsyncRetryPolicy<HttpResponseMessage> _retryPolicy;

        public RetryHandler(AsyncRetryPolicy<HttpResponseMessage> retryPolicy)
        {
            _retryPolicy = retryPolicy;
            InnerHandler = new HttpClientHandler();
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return await _retryPolicy.ExecuteAsync(async () =>
            {
                // Clone request for retry (original may be disposed)
                var clonedRequest = await CloneRequestAsync(request);
                return await base.SendAsync(clonedRequest, cancellationToken);
            });
        }

        private async Task<HttpRequestMessage> CloneRequestAsync(HttpRequestMessage request)
        {
            var clone = new HttpRequestMessage(request.Method, request.RequestUri)
            {
                Version = request.Version
            };

            if (request.Content != null)
            {
                var contentBytes = await request.Content.ReadAsByteArrayAsync();
                clone.Content = new ByteArrayContent(contentBytes);

                foreach (var header in request.Content.Headers)
                {
                    clone.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
                }
            }

            foreach (var header in request.Headers)
            {
                clone.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }

            return clone;
        }
    }
}
