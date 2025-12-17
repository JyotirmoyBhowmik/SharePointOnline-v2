using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography.X509Certificates;

namespace GRC.Infrastructure.Authentication;

/// <summary>
/// Provides Azure AD authentication using X.509 certificate
/// </summary>
public class CertificateAuthProvider
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<CertificateAuthProvider> _logger;
    private ClientCertificateCredential? _credential;

    public CertificateAuthProvider(IConfiguration configuration, ILogger<CertificateAuthProvider> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>
    /// Gets an access token for Microsoft Graph API
    /// </summary>
    public async Task<AccessToken> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        if (_credential == null)
        {
            _credential = CreateCredential();
        }

        var tokenRequestContext = new TokenRequestContext(new[] { "https://graph.microsoft.com/.default" });
        var token = await _credential.GetTokenAsync(tokenRequestContext, cancellationToken);

        _logger.LogDebug("Successfully acquired access token. Expires at: {ExpiresOn}", token.ExpiresOn);

        return token;
    }

    private ClientCertificateCredential CreateCredential()
    {
        var tenantId = _configuration["AzureAd:TenantId"];
        var clientId = _configuration["AzureAd:ClientId"];
        var certificateThumbprint = _configuration["AzureAd:CertificateThumbprint"];
        var certificatePath = _configuration["AzureAd:CertificatePath"];

        if (string.IsNullOrEmpty(tenantId) || string.IsNullOrEmpty(clientId))
        {
            throw new InvalidOperationException("Azure  AD configuration is missing. Check appsettings.json for TenantId and ClientId.");
        }

        X509Certificate2? certificate = null;

        // Try to load from Windows Certificate Store first (production)
        if (!string.IsNullOrEmpty(certificateThumbprint))
        {
            _logger.LogInformation("Loading certificate from Windows Certificate Store with thumbprint: {Thumbprint}", certificateThumbprint);
            
            using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
            store.Open(OpenFlags.ReadOnly);
            var certificates = store.Certificates.Find(X509FindType.FindByThumbprint, certificateThumbprint, validOnly: false);
            
            if (certificates.Count > 0)
            {
                certificate = certificates[0];
                _logger.LogInformation("Certificate loaded successfully from store");
            }
            else
            {
                _logger.LogWarning("Certificate not found in Windows Certificate Store");
            }
        }

        // Fallback to file path (development)
        if (certificate == null && !string.IsNullOrEmpty(certificatePath))
        {
            _logger.LogInformation("Loading certificate from file: {Path}", certificatePath);
            
            var certificatePassword = _configuration["AzureAd:CertificatePassword"];
            certificate = new X509Certificate2(certificatePath, certificatePassword);
            
            _logger.LogInformation("Certificate loaded successfully from file");
        }

        if (certificate == null)
        {
            throw new InvalidOperationException("No certificate configured. Set either CertificateThumbprint or CertificatePath in appsettings.json.");
        }

        return new ClientCertificateCredential(tenantId, clientId, certificate);
    }

    /// <summary>
    /// Creates a credential instance for use with Microsoft Graph SDK
    /// </summary>
    public ClientCertificateCredential GetCredential()
    {
        if (_credential == null)
        {
            _credential = CreateCredential();
        }

        return _credential;
    }
}
