using Microsoft.Graph;
using Microsoft.Graph.Models;
using Microsoft.Extensions.Logging;
using GRC.Core.Entities;
using GRC.Infrastructure.Data;

namespace GRC.Modules.Discovery.Services;

/// <summary>
/// Performs recursive directory scanning with 3-level depth enforcement
/// </summary>
public class DriveDeepScanService
{
    private readonly GraphServiceClient _graphClient;
    private readonly GrcDbContext _dbContext;
    private readonly ILogger<DriveDeepScanService> _logger;
    private readonly int _maxDepth = 3;

    public DriveDeepScanService(GraphServiceClient graphClient, GrcDbContext dbContext, ILogger<DriveDeepScanService> logger)
    {
        _graphClient = graphClient;
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <summary>
    /// Scans all drives (document libraries) in a site
    /// </summary>
    public async Task ScanSiteAsync(Guid siteId, string graphSiteId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Starting deep scan for site {SiteId}", siteId);

        var drivesPage = await _graphClient.Sites[graphSiteId]
            .Drives
            .GetAsync(cancellationToken: cancellationToken);

        if (drivesPage?.Value == null)
        {
            _logger.LogWarning("No drives found for site {SiteId}", siteId);
            return;
        }

        foreach (var drive in drivesPage.Value)
        {
            if (drive.Id == null) continue;

            await ScanDriveAsync(siteId, drive.Id, drive.Name ?? "Unknown", cancellationToken);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Deep scan complete for site {SiteId}", siteId);
    }

    private async Task ScanDriveAsync(Guid siteId, string driveId, string driveName, CancellationToken cancellationToken)
    {
        _logger.LogDebug("Scanning drive: {DriveName} ({DriveId})", driveName, driveId);

        // Store drive as root object (Level 0)
        var driveObject = new GRC.Core.Entities.DirectoryObject
        {
            ObjectId = Guid.NewGuid(),
            SiteId = siteId,
            DriveId = driveId,
            ItemId = driveId,
            Name = driveName,
            Type = "drive",
            Path = driveName.ToLowerInvariant().Replace(" ", "_"), // ltree path
            Level = 0,
            CreatedDateTime = DateTime.UtcNow,
            LastModifiedDateTime = DateTime.UtcNow
        };

        _dbContext.DirectoryObjects.Add(driveObject);

        // Scan root folder recursively
        try
        {
            var rootItem = await _graphClient.Drives[driveId]
                .Items["root"]
                .GetAsync(cancellationToken: cancellationToken);

            if (rootItem?.Id != null)
            {
                await ScanFolderRecursiveAsync(siteId, driveId, rootItem.Id, driveObject.Path, 1, cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to scan drive {DriveId}", driveId);
        }
    }

    private async Task ScanFolderRecursiveAsync(
        Guid siteId,
        string driveId,
        string folderId,
        string parentPath,
        int currentLevel,
        CancellationToken cancellationToken)
    {
        if (currentLevel > _maxDepth)
        {
            _logger.LogTrace("Reached max depth {MaxDepth}, stopping recursion", _maxDepth);
            return;
        }

        var childrenPage = await _graphClient.Drives[driveId]
            .Items[folderId]
            .Children
            .GetAsync(config =>
            {
                config.QueryParameters.Top = 200;
                config.QueryParameters.Select = new[] { "id", "name", "folder", "file", "size", "createdDateTime", "lastModifiedDateTime" };
            }, cancellationToken);

        if (childrenPage?.Value == null)
        {
            return;
        }

        foreach (var item in childrenPage.Value)
        {
            if (item.Id == null || item.Name == null) continue;

            var itemPath = $"{parentPath}.{SanitizePath(item.Name)}";
            var isFolder = item.Folder != null;

            var dirObject = new GRC.Core.Entities.DirectoryObject
            {
                ObjectId = Guid.NewGuid(),
                SiteId = siteId,
                DriveId = driveId,
                ItemId = item.Id,
                Name = item.Name,
                Type = isFolder ? "folder" : "file",
                Path = itemPath,
                Level = currentLevel,
                SizeBytes = item.Size,
                CreatedDateTime = item.CreatedDateTime?.DateTime,
                LastModifiedDateTime = item.LastModifiedDateTime?.DateTime
            };

            _dbContext.DirectoryObjects.Add(dirObject);

            // Recurse into subfolders (only if not at max depth)
            if (isFolder && currentLevel < _maxDepth)
            {
                await ScanFolderRecursiveAsync(siteId, driveId, item.Id, itemPath, currentLevel + 1, cancellationToken);
            }
        }
    }

    /// <summary>
    /// Sanitizes folder/file names for ltree path format
    /// ltree requires alphanumeric and underscore only
    /// </summary>
    private string SanitizePath(string name)
    {
        return string.Concat(name.Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-'))
            .ToLowerInvariant()
            .Replace("-", "_");
    }
}
