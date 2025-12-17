using Microsoft.Extensions.Logging;
using GRC.Core.Entities;
using GRC.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace GRC.Modules.Audit.Services;

/// <summary>
/// Manages Office 365 Management Activity API subscriptions
/// </summary>
public class AuditSubscriptionService
{
    private readonly HttpClient _httpClient;
    private readonly GrcDbContext _dbContext;
    private readonly ILogger<AuditSubscriptionService> _logger;
    private readonly string _baseUrl = "https://manage.office.com/api/v1.0";

    public AuditSubscriptionService(HttpClient httpClient, GrcDbContext dbContext, ILogger<AuditSubscriptionService> logger)
    {
        _httpClient = httpClient;
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <summary>
    /// Enables audit log subscription for SharePoint and Azure AD
    /// </summary>
    public async Task<bool> EnableSubscriptionAsync(string tenantId, string contentType, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Enabling subscription for content type: {ContentType}", contentType);

        try
        {
            var url = $"{_baseUrl}/{tenantId}/activity/feed/subscriptions/start?contentType={contentType}";
            
            var response = await _httpClient.PostAsync(url, null, cancellationToken);
            response.EnsureSuccessStatusCode();

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogInformation("Subscription enabled successfully: {Content}", content);

            // Initialize ingestion cursor if not exists
            var cursor = await _dbContext.IngestionCursors
                .FirstOrDefaultAsync(c => c.ContentType == contentType, cancellationToken);

            if (cursor == null)
            {
                _dbContext.IngestionCursors.Add(new IngestionCursor
                {
                    Id = Guid.NewGuid(),
                    ContentType = contentType,
                    LastIngestedAt = DateTime.UtcNow.AddHours(-24) // Start from 24 hours ago
                });

                await _dbContext.SaveChangesAsync(cancellationToken);
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to enable subscription for {ContentType}", contentType);
            return false;
        }
    }

    /// <summary>
    /// Lists available content blobs for a subscription
    /// </summary>
    public async Task<List<ContentBlob>> ListAvailableContentAsync(
        string tenantId,
        string contentType,
        DateTime startTime,
        DateTime endTime,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Listing available content for {ContentType} from {StartTime} to {EndTime}",
            contentType, startTime, endTime);

        var blobs = new List<ContentBlob>();

        try
        {
            var url = $"{_baseUrl}/{tenantId}/activity/feed/subscriptions/content?" +
                     $"contentType={contentType}&" +
                     $"startTime={startTime:yyyy-MM-ddTHH:mm:ss}&" +
                     $"endTime={endTime:yyyy-MM-ddTHH:mm:ss}";

            var response = await _httpClient.GetAsync(url, cancellationToken);
            response.EnsureSuccessStatusCode();

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            blobs = JsonSerializer.Deserialize<List<ContentBlob>>(content) ?? new List<ContentBlob>();

            _logger.LogInformation("Found {Count} content blobs", blobs.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to list available content for {ContentType}", contentType);
        }

        return blobs;
    }
}

public class ContentBlob
{
    public required string ContentUri { get; set; }
    public string? ContentId { get; set; }
    public DateTime ContentCreated { get; set; }
    public DateTime ContentExpiration { get; set; }
}
