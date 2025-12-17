namespace GRC.Core.Entities;

/// <summary>
/// Represents a user or security principal
/// </summary>
public class Principal
{
    public Guid PrincipalId { get; set; }
    
    public string? DisplayName { get; set; }
    
    public string? Email { get; set; }
    
    /// <summary>
    /// Type: 'User', 'SPGroup', 'AADGroup'
    /// </summary>
    public required string Type { get; set; }
    
    /// <summary>
    /// Indicates if group membership has been expanded to individual users
    /// </summary>
    public bool IsExpanded { get; set; }
}
