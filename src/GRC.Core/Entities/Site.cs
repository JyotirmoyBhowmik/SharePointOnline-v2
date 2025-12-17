using System.Text.Json.Serialization;

namespace GRC.Core.Entities;

/// <summary>
/// Represents a SharePoint site collection in the inventory
/// </summary>
public class Site
{
    public Guid SiteId { get; set; }
    
    public required string Url { get; set; }
    
    public string? Title { get; set; }
    
    /// <summary>
    /// Storage quota in megabytes
    /// </summary>
    public long? StorageQuotaMB { get; set; }
    
    /// <summary>
    /// Currently used storage in megabytes
    /// </summary>
    public long? StorageUsedMB { get; set; }
    
    public DateTime? LastActivityDate { get; set; }
    
    /// <summary>
    /// Timestamp of the last successful scan
    /// </summary>
    public DateTime? LastScannedAt { get; set; }
    
    /// <summary>
    /// Delta token for incremental scans
    /// </summary>
    public string? DeltaToken { get; set; }
    
    [JsonIgnore]
    public virtual ICollection<DirectoryObject> DirectoryObjects { get; set; } = new List<DirectoryObject>();
}
