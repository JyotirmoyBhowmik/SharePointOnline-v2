using Microsoft.Graph;
using Microsoft.Extensions.Logging;
using GRC.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GRC.Modules.Advanced.Services;

/// <summary>
/// Analyzes version history to detect storage bloat
/// </summary>
public class VersionAnalyticsService
{
    private readonly GraphServiceClient _graphClient;
    private readonly GrcDbContext _dbContext;
    private readonly ILogger<VersionAnalyticsService> _logger;

    public VersionAnalyticsService(GraphServiceClient graphClient, GrcDbContext dbContext, ILogger<VersionAnalyticsService> logger)
    {
        _graphClient = graphClient;
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <summary>
    /// Analyzes version bloat for a specific site
    /// </summary>
    public async Task<VersionBloatReport> AnalyzeSiteAsync(Guid siteId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Analyzing version bloat for site {SiteId}", siteId);

        var site = await _dbContext.Sites.FindAsync(new object[] { siteId }, cancellationToken);
        if (site == null)
        {
            throw new ArgumentException($"Site {siteId} not found");
        }

        var report = new VersionBloatReport
        {
            SiteId = siteId,
            SiteUrl = site.Url,
            AnalyzedAt = DateTime.UtcNow,
            FileMetrics = new List<FileVersionMetric>()
        };

        try
        {
            // Get all drives for this site
            var drives = await _dbContext.DirectoryObjects
                .Where(d => d.SiteId == siteId && d.Type == "drive")
                .ToListAsync(cancellationToken);

            long totalBloat = 0;

            foreach (var drive in drives)
            {
                // Get all files in this drive
                var files = await _dbContext.DirectoryObjects
                    .Where(d => d.SiteId == siteId && d.DriveId == drive.DriveId && d.Type == "file")
                    .ToListAsync(cancellationToken);

                foreach (var file in files)
                {
                    try
                    {
                        // Get version history from Graph API
                        var versions = await _graphClient.Drives[drive.DriveId]
                            .Items[file.ItemId]
                            .Versions
                            .GetAsync(cancellationToken: cancellationToken);

                        if (versions?.Value != null && versions.Value.Count > 1)
                        {
                            // Calculate bloat (all versions except current)
                            var versionBloat = versions.Value
                                .Skip(1) // Skip current version
                                .Sum(v => v.Size ?? 0);

                            totalBloat += versionBloat;

                            if (versionBloat > 0)
                            {
                                report.FileMetrics.Add(new FileVersionMetric
                                {
                                    FileName = file.Name,
                                    FilePath = file.Path ?? "",
                                    CurrentSize = file.SizeBytes ?? 0,
                                    VersionCount = versions.Value.Count,
                                    VersionBloatBytes = versionBloat,
                                    PotentialSavingsMB = versionBloat / (1024.0 * 1024.0)
                                });
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to analyze versions for file {FileName}", file.Name);
                    }
                }
            }

            report.TotalBloatMB = totalBloat / (1024.0 * 1024.0);
            report.TotalBloatGB = totalBloat / (1024.0 * 1024.0 * 1024.0);
            report.FilesWithBloat = report.FileMetrics.Count;

            _logger.LogInformation("Version analysis complete for site {SiteId}: {BloatGB:F2} GB bloat across {FileCount} files",
                siteId, report.TotalBloatGB, report.FilesWithBloat);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to analyze version bloat for site {SiteId}", siteId);
            throw;
        }

        return report;
    }
}

public class VersionBloatReport
{
    public Guid SiteId { get; set; }
    public required string SiteUrl { get; set; }
    public DateTime AnalyzedAt { get; set; }
    public double TotalBloatMB { get; set; }
    public double TotalBloatGB { get; set; }
    public int FilesWithBloat { get; set; }
    public required List<FileVersionMetric> FileMetrics { get; set; }
}

public class FileVersionMetric
{
    public required string FileName { get; set; }
    public required string FilePath { get; set; }
    public long CurrentSize { get; set; }
    public int VersionCount { get; set; }
    public long VersionBloatBytes { get; set; }
    public double PotentialSavingsMB { get; set; }
}
