using System.Text.Json.Serialization;

namespace GRC.Core.Entities;

/// <summary>
/// Represents a flattened, effective permission (who has access to what)
/// </summary>
public class EffectivePermission
{
    public Guid Id { get; set; }
    
    public Guid SiteId { get; set; }
    
    public Guid ObjectId { get; set; }
    
    public Guid PrincipalId { get; set; }
    
    /// <summary>
    /// Permission level: 'Read', 'Contribute', 'Full Control', etc.
    /// </summary>
    public required string PermissionLevel { get; set; }
    
    /// <summary>
    /// How permission was granted: 'Direct', 'SPGroup:GroupName', 'AADGroup:GroupName'
    /// </summary>
    public required string GrantedVia { get; set; }
    
    public bool HasBrokenInheritance { get; set; }
    
    public DateTime DetectedAt { get; set; }
    
    [JsonIgnore]
    public virtual DirectoryObject? DirectoryObject { get; set; }
    
    [JsonIgnore]
    public virtual Principal? Principal { get; set; }
}
