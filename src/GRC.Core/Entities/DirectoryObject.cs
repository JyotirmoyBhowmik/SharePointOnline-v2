using System.Text.Json.Serialization;

namespace GRC.Core.Entities;

/// <summary>
/// Represents a drive, folder, or file in the SharePoint hierarchy
/// </summary>
public class DirectoryObject
{
    public Guid ObjectId { get; set; }
    
    public Guid SiteId { get; set; }
    
    public required string DriveId { get; set; }
    
    public required string ItemId { get; set; }
    
    public required string Name { get; set; }
    
    /// <summary>
    /// Type: 'drive', 'folder', 'file'
    /// </summary>
    public required string Type { get; set; }
    
    /// <summary>
    /// Hierarchical path using ltree notation (e.g., 'SiteA.DocLib.Folder1.SubFolder')
    /// </summary>
    public string? Path { get; set; }
    
    /// <summary>
    /// Depth level in hierarchy (0 = root, max 3 per requirements)
    /// </summary>
    public int Level { get; set; }
    
    public long? SizeBytes { get; set; }
    
    public DateTime? CreatedDateTime { get; set; }
    
    public DateTime? LastModifiedDateTime { get; set; }
    
    [JsonIgnore]
    public virtual Site? Site { get; set; }
    
    [JsonIgnore]
    public virtual ICollection<EffectivePermission> Permissions { get; set; } = new List<EffectivePermission>();
}
