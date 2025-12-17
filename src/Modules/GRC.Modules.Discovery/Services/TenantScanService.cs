using Microsoft.Graph;
using Microsoft.Graph.Models;
using Microsoft.Extensions.Logging;
using GRC.Core.Entities;
using GRC.Infrastructure.Data;

namespace GRC.Modules.Discovery.Services;

/// <summary>
/// Enumerates all SharePoint site collections in the tenant
/// </summary>
public class TenantScanService
{
    private readonly GraphServiceClient _graphClient;
    private readonly GrcDbContext _dbContext;
    private readonly ILogger<TenantScanService> _logger;

    public TenantScanService(GraphServiceClient graphClient, GrcDbContext dbContext, ILogger<TenantScanService> logger)
    {
        _graphClient = graphClient;
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <summary>
    /// Scans all site collections and updates the inventory
    /// </summary>
    /// <returns>Number of sites discovered</returns>
    public async Task<int> ScanAllSitesAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Starting tenant-wide site scan");

        var sitesDiscovered = 0;
        var sitesPage = await _graphClient.Sites
            .GetAsync(config =>
            {
                config.QueryParameters.Select = new[] { "id", "webUrl", "name", "createdDateTime", "lastModifiedDateTime" };
                config.QueryParameters.Top = 100; // Page size
            }, cancellationToken);

        if (sitesPage?.Value == null)
        {
            _logger.LogWarning("No sites returned from Graph API");
            return 0;
        }

        var pageIterator = PageIterator<Microsoft.Graph.Models.Site, SiteCollectionResponse>
            .CreatePageIterator(_graphClient, sitesPage, async (site) =>
            {
                await ProcessSiteAsync(site, cancellationToken);
                sitesDiscovered++;
                return true; // Continue iteration
            });

        await pageIterator.IterateAsync(cancellationToken);

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Tenant scan complete. Discovered {Count} sites", sitesDiscovered);

        return sitesDiscovered;
    }

    private async Task ProcessSiteAsync(Microsoft.Graph.Models.Site graphSite, CancellationToken cancellationToken)
    {
        if (graphSite.Id == null || graphSite.WebUrl == null)
        {
            return;
        }

        var siteId = Guid.Parse(graphSite.Id.Split(',')[1]); // Graph returns composite ID: "tenant,siteGuid,webId"

        var existingSite = await _dbContext.Sites.FindAsync(new object[] { siteId }, cancellationToken);

        if (existingSite != null)
        {
            // Update existing
            existingSite.Title = graphSite.DisplayName;
            existingSite.LastActivityDate = graphSite.LastModifiedDateTime?.DateTime;
            _logger.LogDebug("Updated site: {Url}", graphSite.WebUrl);
        }
        else
        {
            // Insert new
            var newSite = new GRC.Core.Entities.Site
            {
                SiteId = siteId,
                Url = graphSite.WebUrl,
                Title = graphSite.DisplayName,
                LastActivityDate = graphSite.LastModifiedDateTime?.DateTime
            };

            _dbContext.Sites.Add(newSite);
            _logger.LogDebug("Discovered new site: {Url}", graphSite.WebUrl);
        }

        // Fetch storage quota (requires additional call)
        try
        {
            var siteDetails = await _graphClient.Sites[graphSite.Id]
                .GetAsync(config =>
                {
                    config.QueryParameters.Select = new[] { "quota" };
                }, cancellationToken);

            if (siteDetails?.SharepointIds?.SiteId != null && existingSite != null)
            {
                // Note: Graph API doesn't directly expose quota in simple format
                // This would require SharePoint Admin API or custom logic
                _logger.LogDebug("Storage quota retrieval not fully implemented via Graph API");
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch storage details for site {SiteId}", siteId);
        }
    }
}
