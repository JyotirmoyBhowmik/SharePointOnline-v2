using Microsoft.Graph;
using Microsoft.Graph.Models;
using Microsoft.Extensions.Logging;
using GRC.Infrastructure.Data;

namespace GRC.Modules.Discovery.Services;

/// <summary>
/// Manages delta query tokens for incremental scans
/// </summary>
public class DeltaQueryService
{
    private readonly GraphServiceClient _graphClient;
    private readonly GrcDbContext _dbContext;
    private readonly ILogger<DeltaQueryService> _logger;

    public DeltaQueryService(GraphServiceClient graphClient, GrcDbContext dbContext, ILogger<DeltaQueryService> logger)
    {
        _graphClient = graphClient;
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <summary>
    /// Retrieves changes since last scan using delta query
    /// </summary>
    public async Task<DeltaResult> GetChangesAsync(string driveId, string? deltaToken, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting delta changes for drive {DriveId}", driveId);

        var changes = new List<DriveItem>();
        
        try
        {
            // Initial delta request
            if (string.IsNullOrEmpty(deltaToken))
            {
                _logger.LogInformation("Performing initial delta scan (no previous token)");
                
                var deltaPage = await _graphClient.Drives[driveId]
                    .Root
                    .Delta()
                    .GetAsync(cancellationToken: cancellationToken);

                if (deltaPage?.Value != null)
                {
                    changes.AddRange(deltaPage.Value);

                    // Handle pagination
                    while (deltaPage?.OdataNextLink != null)
                    {
                        var nextPageRequest = new Microsoft.Graph.Drives.Item.Items.Item.Delta.DeltaRequestBuilder(
                            deltaPage.OdataNextLink,
                            _graphClient.RequestAdapter);
                        
                        deltaPage = await nextPageRequest.GetAsync(cancellationToken: cancellationToken);
                        
                        if (deltaPage?.Value != null)
                        {
                            changes.AddRange(deltaPage.Value);
                        }
                    }

                    // Extract delta link (contains new token)
                    var newDeltaToken = ExtractDeltaToken(deltaPage?.OdataDeltaLink);
                    
                    return new DeltaResult
                    {
                        Changes = changes,
                        DeltaToken = newDeltaToken,
                        IsInitialScan = true
                    };
                }
            }
            else
            {
                _logger.LogInformation("Performing incremental delta scan with existing token");
                
                // Use existing delta token
                var deltaRequestUrl = $"https://graph.microsoft.com/v1.0/drives/{driveId}/root/delta?token={deltaToken}";
                var deltaPage = await _graphClient.Drives[driveId]
                    .Root
                    .Delta()
                    .GetAsync(cancellationToken: cancellationToken);

                if (deltaPage?.Value != null)
                {
                    changes.AddRange(deltaPage.Value);

                    while (deltaPage?.OdataNextLink != null)
                    {
                        var nextPageRequest = new Microsoft.Graph.Drives.Item.Items.Item.Delta.DeltaRequestBuilder(
                            deltaPage.OdataNextLink,
                            _graphClient.RequestAdapter);
                        
                        deltaPage = await nextPageRequest.GetAsync(cancellationToken: cancellationToken);
                        
                        if (deltaPage?.Value != null)
                        {
                            changes.AddRange(deltaPage.Value);
                        }
                    }

                    var newDeltaToken = ExtractDeltaToken(deltaPage?.OdataDeltaLink);
                    
                    return new DeltaResult
                    {
                        Changes = changes,
                        DeltaToken = newDeltaToken,
                        IsInitialScan = false
                    };
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve delta changes for drive {DriveId}", driveId);
            throw;
        }

        return new DeltaResult
        {
            Changes = new List<DriveItem>(),
            DeltaToken = deltaToken,
            IsInitialScan = false
        };
    }

    private string? ExtractDeltaToken(string? deltaLink)
    {
        if (string.IsNullOrEmpty(deltaLink))
        {
            return null;
        }

        // Delta link format: https://graph.microsoft.com/v1.0/...?token=TOKENVALUE
        var uri = new Uri(deltaLink);
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        return query["token"];
    }

    /// <summary>
    /// Validates if a changed item respects the 3-level depth constraint
    /// </summary>
    public bool IsWithinDepthLimit(DriveItem item, int maxDepth = 3)
    {
        if (item.ParentReference?.Path == null)
        {
            return true; // Root level items
        }

        var pathSegments = item.ParentReference.Path.Split('/');
        var depth = pathSegments.Length - 3; // Subtract "/drives/{driveId}"

        return depth <= maxDepth;
    }
}

/// <summary>
/// Result of a delta query operation
/// </summary>
public class DeltaResult
{
    public required List<DriveItem> Changes { get; set; }
    public string? DeltaToken { get; set; }
    public bool IsInitialScan { get; set; }
}
