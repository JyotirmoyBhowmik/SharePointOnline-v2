using Microsoft.Extensions.Logging;
using GRC.Core.Entities;
using GRC.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace GRC.Modules.Audit.Services;

/// <summary>
/// Ingests audit log entries from Office 365 Management Activity API blobs
/// </summary>
public class AuditIngestionService
{
    private readonly HttpClient _httpClient;
    private readonly GrcDbContext _dbContext;
    private readonly ILogger<AuditIngestionService> _logger;

    public AuditIngestionService(HttpClient httpClient, GrcDbContext dbContext, ILogger<AuditIngestionService> logger)
    {
        _httpClient = httpClient;
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <summary>
    /// Downloads and processes a content blob
    /// </summary>
    public async Task<int> IngestContentBlobAsync(string contentUri, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Ingesting content from {ContentUri}", contentUri);

        try
        {
            var response = await _httpClient.GetAsync(contentUri, cancellationToken);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var entries = JsonSerializer.Deserialize<List<JsonElement>>(json);

            if (entries == null || entries.Count == 0)
            {
                _logger.LogWarning("No entries found in content blob");
                return 0;
            }

            var activityLogs = new List<ActivityLog>();

            foreach (var entry in entries)
            {
                var log = ParseAuditEntry(entry);
                if (log != null)
                {
                    activityLogs.Add(log);
                }
            }

            // Bulk insert
            await _dbContext.ActivityLogs.AddRangeAsync(activityLogs, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Ingested {Count} audit log entries", activityLogs.Count);

            return activityLogs.Count;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to ingest content blob from {ContentUri}", contentUri);
            return 0;
        }
    }

    private ActivityLog? ParseAuditEntry(JsonElement entry)
    {
        try
        {
            var operation = entry.GetProperty("Operation").GetString();
            var creationTime = entry.GetProperty("CreationTime").GetDateTime();

            var log = new ActivityLog
            {
                LogId = Guid.NewGuid(),
                EventTime = creationTime,
                Operation = operation ?? "Unknown",
                UserId = entry.TryGetProperty("UserId", out var userId) ? userId.GetString() : null,
                UserEmail = entry.TryGetProperty("UserKey", out var userKey) ? userKey.GetString() : null,
                SiteUrl = entry.TryGetProperty("SiteUrl", out var siteUrl) ? siteUrl.GetString() : null,
                ItemPath = entry.TryGetProperty("SourceRelativeUrl", out var path) ? path.GetString() : null,
                ClientIP = entry.TryGetProperty("ClientIP", out var ip) ? ip.GetString() : null,
                RawDataJson = entry.GetRawText() // Store complete JSON
            };

            return log;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse audit entry");
            return null;
        }
    }
}
