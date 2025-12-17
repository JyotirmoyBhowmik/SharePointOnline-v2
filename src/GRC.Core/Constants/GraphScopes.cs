namespace GRC.Core.Constants;

/// <summary>
/// Azure AD and Microsoft Graph permission scopes
/// </summary>
public static class GraphScopes
{
    /// <summary>
    /// Read all site collections
    /// </summary>
    public const string SitesReadAll = "Sites.Read.All";
    
    /// <summary>
    /// Read specific site collections (granular permission)
    /// </summary>
    public const string SitesSelected = "Sites.Selected";
    
    /// <summary>
    /// Read directory data (for expanding Azure AD groups)
    /// </summary>
    public const string DirectoryReadAll = "Directory.Read.All";
    
    /// <summary>
    /// Read audit logs
    /// </summary>
    public const string AuditLogReadAll = "AuditLog.Read.All";
    
    /// <summary>
    /// Send emails as the application
    /// </summary>
    public const string MailSend = "Mail.Send";
    
    /// <summary>
    /// Default scope for resource (.default means all configured permissions)
    /// </summary>
    public const string Default = "https://graph.microsoft.com/.default";
}
