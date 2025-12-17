using Microsoft.Graph;
using Microsoft.Graph.Models;
using Microsoft.Extensions.Logging;
using GRC.Core.Entities;
using GRC.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GRC.Modules.RBAC.Services;

/// <summary>
/// Flattens permissions by expanding nested groups to individual users
/// </summary>
public class PermissionFlattenerService
{
    private readonly GraphServiceClient _graphClient;
    private readonly GrcDbContext _dbContext;
    private readonly GroupExpansionService _groupExpansion;
    private readonly ILogger<PermissionFlattenerService> _logger;

    public PermissionFlattenerService(
        GraphServiceClient graphClient,
        GrcDbContext dbContext,
        GroupExpansionService groupExpansion,
        ILogger<PermissionFlattenerService> logger)
    {
        _graphClient = graphClient;
        _dbContext = dbContext;
        _groupExpansion = groupExpansion;
        _logger = logger;
    }

    /// <summary>
    /// Flattens all permissions for a directory object (drive item)
    /// </summary>
    public async Task<List<EffectivePermission>> FlattenPermissionsAsync(Guid objectId, CancellationToken cancellationToken = default)
    {
        var dirObject = await _dbContext.DirectoryObjects
            .FirstOrDefaultAsync(d => d.ObjectId == objectId, cancellationToken);

        if (dirObject == null)
        {
            throw new ArgumentException($"Directory object {objectId} not found");
        }

        _logger.LogInformation("Flattening permissions for {Type} '{Name}'", dirObject.Type, dirObject.Name);

        var effectivePermissions = new List<EffectivePermission>();

        // Get permissions from Graph API
        try
        {
            var permissions = await _graphClient.Drives[dirObject.DriveId]
                .Items[dirObject.ItemId]
                .Permissions
                .GetAsync(cancellationToken: cancellationToken);

            if (permissions?.Value == null)
            {
                _logger.LogWarning("No permissions found for object {ObjectId}", objectId);
                return effectivePermissions;
            }

            foreach (var permission in permissions.Value)
            {
                if (permission.GrantedToIdentitiesV2 != null)
                {
                    foreach (var identity in permission.GrantedToIdentitiesV2)
                    {
                        await ProcessIdentityAsync(objectId, dirObject.SiteId, permission, identity, effectivePermissions, cancellationToken);
                    }
                }
                else if (permission.GrantedToV2 != null)
                {
                    await ProcessIdentityAsync(objectId, dirObject.SiteId, permission, permission.GrantedToV2, effectivePermissions, cancellationToken);
                }
            }

            // Save to database
            foreach (var ep in effectivePermissions)
            {
                _dbContext.EffectivePermissions.Add(ep);
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to flatten permissions for object {ObjectId}", objectId);
            throw;
        }

        return effectivePermissions;
    }

    private async Task ProcessIdentityAsync(
        Guid objectId,
        Guid siteId,
        Permission permission,
        SharePointIdentitySet identity,
        List<EffectivePermission> effectivePermissions,
        CancellationToken cancellationToken)
    {
        var permissionLevel = string.Join(", ", permission.Roles ?? new List<string>());

        // Direct user assignment
        if (identity.User != null)
        {
            var principalId = await EnsurePrincipalExistsAsync(
                identity.User.Id,
                identity.User.DisplayName,
                identity.User.Email,
                "User",
                cancellationToken);

            effectivePermissions.Add(new EffectivePermission
            {
                Id = Guid.NewGuid(),
                SiteId = siteId,
                ObjectId = objectId,
                PrincipalId = principalId,
                PermissionLevel = permissionLevel,
                GrantedVia = "Direct",
                HasBrokenInheritance = permission.InheritedFrom == null,
                DetectedAt = DateTime.UtcNow
            });
        }
        // SharePoint Group
        else if (identity.SiteGroup != null)
        {
            _logger.LogDebug("Expanding SharePoint Group: {GroupName}", identity.SiteGroup.DisplayName);
            
            var members = await _groupExpansion.ExpandSharePointGroupAsync(siteId, identity.SiteGroup.Id, cancellationToken);

            foreach (var member in members)
            {
                effectivePermissions.Add(new EffectivePermission
                {
                    Id = Guid.NewGuid(),
                    SiteId = siteId,
                    ObjectId = objectId,
                    PrincipalId = member.PrincipalId,
                    PermissionLevel = permissionLevel,
                    GrantedVia = $"SPGroup:{identity.SiteGroup.DisplayName}",
                    HasBrokenInheritance = permission.InheritedFrom == null,
                    DetectedAt = DateTime.UtcNow
                });
            }
        }
        // Azure AD Group
        else if (identity.Group != null)
        {
            _logger.LogDebug("Expanding Azure AD Group: {GroupName}", identity.Group.DisplayName);

            var members = await _groupExpansion.ExpandAzureADGroupAsync(identity.Group.Id, cancellationToken);

            foreach (var member in members)
            {
                effectivePermissions.Add(new EffectivePermission
                {
                    Id = Guid.NewGuid(),
                    SiteId = siteId,
                    ObjectId = objectId,
                    PrincipalId = member.PrincipalId,
                    PermissionLevel = permissionLevel,
                    GrantedVia = $"AADGroup:{identity.Group.DisplayName}",
                    HasBrokenInheritance = permission.InheritedFrom == null,
                    DetectedAt = DateTime.UtcNow
                });
            }
        }
    }

    private async Task<Guid> EnsurePrincipalExistsAsync(
        string? externalId,
        string? displayName,
        string? email,
        string type,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(externalId))
        {
            externalId = Guid.NewGuid().ToString();
        }

        var principalId = Guid.Parse(externalId);

        var existing = await _dbContext.Principals.FindAsync(new object[] { principalId }, cancellationToken);

        if (existing == null)
        {
            var principal = new Principal
            {
                PrincipalId = principalId,
                DisplayName = displayName,
                Email = email,
                Type = type
            };

            _dbContext.Principals.Add(principal);
        }

        return principalId;
    }
}
