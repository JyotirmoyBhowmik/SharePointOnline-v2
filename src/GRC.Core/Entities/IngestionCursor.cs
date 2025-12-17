namespace GRC.Core.Entities;

/// <summary>
/// Tracks ingestion progress for audit log subscriptions
/// </summary>
public class IngestionCursor
{
    public Guid Id { get; set; }
    
    /// <summary>
    /// Content type: 'Audit.SharePoint', 'Audit.AzureActiveDirectory'
    /// </summary>
    public required string ContentType { get; set; }
    
    public string? LastContentUri { get; set; }
    
    public DateTime? LastIngestedAt { get; set; }
}
