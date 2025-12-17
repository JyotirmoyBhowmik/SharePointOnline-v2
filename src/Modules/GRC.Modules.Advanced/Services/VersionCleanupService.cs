using Microsoft.Graph;
using Microsoft.Extensions.Logging;

namespace GRC.Modules.Advanced.Services;

/// <summary>
/// Manages automated cleanup of old file versions
/// </summary>
public class VersionCleanupService
{
    private readonly GraphServiceClient _graphClient;
    private readonly ILogger<VersionCleanupService> _logger;

    public VersionCleanupService(GraphServiceClient graphClient, ILogger<VersionCleanupService> logger)
    {
        _graphClient = graphClient;
        _logger = logger;
    }

    /// <summary>
    /// Deletes old versions keeping only the last N versions
    /// </summary>
    public async Task<CleanupResult> CleanupFileVersionsAsync(
        string driveId,
        string itemId,
        int keepLastNVersions = 5,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Cleaning up versions for item {ItemId}, keeping last {N} versions", itemId, keepLastNVersions);

        var result = new CleanupResult
        {
            DriveId = driveId,
            ItemId = itemId,
            VersionsDeleted = 0,
            SpaceReclaimedBytes = 0
        };

        try
        {
            // Get all versions
            var versions = await _graphClient.Drives[driveId]
                .Items[itemId]
                .Versions
                .GetAsync(cancellationToken: cancellationToken);

            if (versions?.Value == null || versions.Value.Count <= keepLastNVersions)
            {
                _logger.LogInformation("No cleanup needed. Total versions: {Count}", versions?.Value?.Count ?? 0);
                return result;
            }

            // Sort by version ID (descending) and skip the versions we want to keep
            var versionsToDelete = versions.Value
                .OrderByDescending(v => v.Id)
                .Skip(keepLastNVersions)
                .ToList();

            _logger.LogInformation("Deleting {Count} old versions", versionsToDelete.Count);

            // Delete old versions in batches
            foreach (var version in versionsToDelete)
            {
                try
                {
                    if (version.Id != null)
                    {
                        await _graphClient.Drives[driveId]
                            .Items[itemId]
                            .Versions[version.Id]
                            .DeleteAsync(cancellationToken: cancellationToken);

                        result.VersionsDeleted++;
                        result.SpaceReclaimedBytes += version.Size ?? 0;

                        // Small delay to avoid throttling
                        await Task.Delay(100, cancellationToken);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to delete version {VersionId}", version.Id);
                    result.Errors.Add($"Version {version.Id}: {ex.Message}");
                }
            }

            result.SpaceReclaimedMB = result.SpaceReclaimedBytes / (1024.0 * 1024.0);

            _logger.LogInformation("Cleanup complete: Deleted {Count} versions, reclaimed {MB:F2} MB",
                result.VersionsDeleted, result.SpaceReclaimedMB);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to cleanup versions for item {ItemId}", itemId);
            throw;
        }

        return result;
    }

    /// <summary>
    /// Batch cleanup for multiple files
    /// </summary>
    public async Task<List<CleanupResult>> BulkCleanupAsync(
        List<(string DriveId, string ItemId)> items,
        int keepLastNVersions = 5,
        CancellationToken cancellationToken = default)
    {
        var results = new List<CleanupResult>();

        foreach (var (driveId, itemId) in items)
        {
            try
            {
                var result = await CleanupFileVersionsAsync(driveId, itemId, keepLastNVersions, cancellationToken);
                results.Add(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed bulk cleanup for item {ItemId}", itemId);
                results.Add(new CleanupResult
                {
                    DriveId = driveId,
                    ItemId = itemId,
                    Errors = new List<string> { ex.Message }
                });
            }
        }

        return results;
    }
}

public class CleanupResult
{
    public required string DriveId { get; set; }
    public required string ItemId { get; set; }
    public int VersionsDeleted { get; set; }
    public long SpaceReclaimedBytes { get; set; }
    public double SpaceReclaimedMB { get; set; }
    public List<string> Errors { get; set; } = new();
}
