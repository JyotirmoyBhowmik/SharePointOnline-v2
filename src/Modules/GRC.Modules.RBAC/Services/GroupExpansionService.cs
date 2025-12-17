using Microsoft.Graph;
using Microsoft.Extensions.Logging;
using GRC.Core.Entities;

namespace GRC.Modules.RBAC.Services;

/// <summary>
/// Expands SharePoint and Azure AD groups to individual users
/// Handles nested groups (transitive membership)
/// </summary>
public class GroupExpansionService
{
    private readonly GraphServiceClient _graphClient;
    private readonly ILogger<GroupExpansionService> _logger;

    public GroupExpansionService(GraphServiceClient graphClient, ILogger<GroupExpansionService> logger)
    {
        _graphClient = graphClient;
        _logger = logger;
    }

    /// <summary>
    /// Expands a SharePoint Group to individual user members
    /// </summary>
    public async Task<List<Principal>> ExpandSharePointGroupAsync(Guid siteId, string? groupId, CancellationToken cancellationToken = default)
    {
        var members = new List<Principal>();

        if (string.IsNullOrEmpty(groupId))
        {
            _logger.LogWarning("SharePoint Group ID is null, cannot expand");
            return members;
        }

        try
        {
            // Note: Graph API v1.0 doesn't directly expose SharePoint Group membership
            // This would require SharePoint REST API or PnP Core SDK
            // For now, this is a placeholder implementation

            _logger.LogWarning("SharePoint Group expansion requires PnP Core SDK or SharePoint REST API (not fully implemented in Graph v1.0)");

            // TODO: Implement via PnP Core SDK:
            // using var context = await _pnpContextFactory.CreateAsync(siteUri);
            // var group = context.Web.SiteGroups.GetById(groupId);
            // var users = group.Users;

            return members;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to expand SharePoint Group {GroupId}", groupId);
            return members;
        }
    }

    /// <summary>
    /// Expands an Azure AD Group to individual user members (transitive)
    /// Handles nested groups automatically
    /// </summary>
    public async Task<List<Principal>> ExpandAzureADGroupAsync(string? groupId, CancellationToken cancellationToken = default)
    {
        var members = new List<Principal>();

        if (string.IsNullOrEmpty(groupId))
        {
            _logger.LogWarning("Azure AD Group ID is null, cannot expand");
            return members;
        }

        try
        {
            _logger.LogInformation("Expanding Azure AD Group {GroupId} (transitive members)", groupId);

            // Use TransitiveMembers to get all members including nested groups
            var transitiveMembers = await _graphClient.Groups[groupId]
                .TransitiveMembers
                .GraphUser
                .GetAsync(config =>
                {
                    config.QueryParameters.Select = new[] { "id", "displayName", "userPrincipalName", "mail" };
                    config.QueryParameters.Top = 999;
                }, cancellationToken);

            if (transitiveMembers?.Value == null)
            {
                _logger.LogWarning("No members found in Azure AD Group {GroupId}", groupId);
                return members;
            }

            foreach (var user in transitiveMembers.Value)
            {
                if (user.Id == null) continue;

                members.Add(new Principal
                {
                    PrincipalId = Guid.Parse(user.Id),
                    DisplayName = user.DisplayName,
                    Email = user.Mail ?? user.UserPrincipalName,
                    Type = "User",
                    IsExpanded = true
                });
            }

            _logger.LogInformation("Expanded Azure AD Group {GroupId} to {Count} members", groupId, members.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to expand Azure AD Group {GroupId}", groupId);
        }

        return members;
    }
}
