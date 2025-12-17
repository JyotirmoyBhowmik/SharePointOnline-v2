using Microsoft.Graph;
using Microsoft.Extensions.Logging;
using GRC.Core.Entities;
using GRC.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace GRC.Modules.RBAC.Services;

/// <summary>
/// Detects broken inheritance and sharing link anomalies
/// </summary>
public class InheritanceAnalyzerService
{
    private readonly GraphServiceClient _graphClient;
    private readonly GrcDbContext _dbContext;
    private readonly ILogger<InheritanceAnalyzerService> _logger;

    public InheritanceAnalyzerService(GraphServiceClient graphClient, GrcDbContext dbContext, ILogger<InheritanceAnalyzerService> logger)
    {
        _graphClient = graphClient;
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <summary>
    /// Analyzes a directory object for inheritance violations
    /// </summary>
    public async Task<List<InheritanceViolation>> DetectViolationsAsync(Guid objectId, CancellationToken cancellationToken = default)
    {
        var violations = new List<InheritanceViolation>();

        var dirObject = await _dbContext.DirectoryObjects
            .FirstOrDefaultAsync(d => d.ObjectId == objectId, cancellationToken);

        if (dirObject == null)
        {
            return violations;
        }

        try
        {
            var permissions = await _graphClient.Drives[dirObject.DriveId]
                .Items[dirObject.ItemId]
                .Permissions
                .GetAsync(cancellationToken: cancellationToken);

            if (permissions?.Value == null)
            {
                return violations;
            }

            var hasBrokenInheritance = permissions.Value.Any(p => p.InheritedFrom == null && p.Id != "root");
            var sharingLinks = permissions.Value.Where(p => p.Link != null).ToList();

            // Violation: Broken inheritance with active sharing links
            if (hasBrokenInheritance && sharingLinks.Any())
            {
                foreach (var link in sharingLinks)
                {
                    var scope = link.Link?.Scope?.ToString() ?? "Unknown";
                    var type = link.Link?.Type?.ToString() ?? "Unknown";

                    // High-risk: Anonymous or organization-wide links on items with broken inheritance
                    if (scope == "anonymous" || scope == "organization")
                    {
                        var violation = new InheritanceViolation
                        {
                            Id = Guid.NewGuid(),
                            ObjectId = objectId,
                            ViolationType = "StaleSharingLink",
                            Severity = "High",
                            DetailsJson = JsonSerializer.Serialize(new
                            {
                                LinkScope = scope,
                                LinkType = type,
                                PermissionId = link.Id,
                                Message = $"Item has broken inheritance but retains {scope} sharing link"
                            }),
                            DetectedAt = DateTime.UtcNow
                        };

                        violations.Add(violation);
                        _dbContext.InheritanceViolations.Add(violation);

                        _logger.LogWarning("Detected high-risk sharing link on {Name}: {Scope} link with broken inheritance",
                            dirObject.Name, scope);
                    }
                }
            }

            // Violation: Overly permissive links (anyone with link)
            var anonymousLinks = sharingLinks.Where(l => l.Link?.Scope?.ToString() == "anonymous").ToList();
            
            if (anonymousLinks.Any() && dirObject.Type == "folder")
            {
                foreach (var link in anonymousLinks)
                {
                    var violation = new InheritanceViolation
                    {
                        Id = Guid.NewGuid(),
                        ObjectId = objectId,
                        ViolationType = "OverprivilegedSharing",
                        Severity = "Medium",
                        DetailsJson = JsonSerializer.Serialize(new
                        {
                            LinkScope = "anonymous",
                            Message = "Folder has anonymous sharing link (anyone with the link)",
                            PermissionId = link.Id
                        }),
                        DetectedAt = DateTime.UtcNow
                    };

                    violations.Add(violation);
                    _dbContext.InheritanceViolations.Add(violation);
                }
            }

            await _dbContext.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Detected {Count} violations for object {ObjectId}", violations.Count, objectId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to analyze inheritance for object {ObjectId}", objectId);
        }

        return violations;
    }

    /// <summary>
    /// Remediates a violation by removing the problematic sharing link
    /// </summary>
    public async Task RemediateViolationAsync(Guid violationId, CancellationToken cancellationToken = default)
    {
        var violation = await _dbContext.InheritanceViolations
            .FirstOrDefaultAsync(v => v.Id == violationId, cancellationToken);

        if (violation == null)
        {
            throw new ArgumentException($"Violation {violationId} not found");
        }

        var dirObject = await _dbContext.DirectoryObjects
            .FirstOrDefaultAsync(d => d.ObjectId == violation.ObjectId, cancellationToken);

        if (dirObject == null)
        {
            throw new InvalidOperationException($"Directory object not found for violation {violationId}");
        }

        try
        {
            // Parse permission ID from details
            var details = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(violation.DetailsJson ?? "{}");
            
            if (details != null && details.TryGetValue("PermissionId", out var permissionIdElement))
            {
                var permissionId = permissionIdElement.GetString();

                if (!string.IsNullOrEmpty(permissionId))
                {
                    _logger.LogInformation("Removing sharing link {PermissionId} from {Name}", permissionId, dirObject.Name);

                    // Delete the permission (sharing link)
                    await _graphClient.Drives[dirObject.DriveId]
                        .Items[dirObject.ItemId]
                        .Permissions[permissionId]
                        .DeleteAsync(cancellationToken: cancellationToken);

                    // Mark as resolved
                    violation.ResolvedAt = DateTime.UtcNow;
                    violation.ResolvedBy = "System";

                    await _dbContext.SaveChangesAsync(cancellationToken);

                    _logger.LogInformation("Successfully remediated violation {ViolationId}", violationId);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to remediate violation {ViolationId}", violationId);
            throw;
        }
    }
}
