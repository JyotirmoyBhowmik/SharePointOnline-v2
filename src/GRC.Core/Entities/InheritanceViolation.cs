namespace GRC.Core.Entities;

/// <summary>
/// Represents a detected permission or inheritance anomaly
/// </summary>
public class InheritanceViolation
{
    public Guid Id { get; set; }
    
    public Guid ObjectId { get; set; }
    
    /// <summary>
    /// Type: 'StaleSharingLink', 'OrphanedPermission', 'OverprivilegedGroup'
    /// </summary>
    public required string ViolationType { get; set; }
    
    /// <summary>
    /// Severity: 'High', 'Medium', 'Low'
    /// </summary>
    public required string Severity { get; set; }
    
    /// <summary>
    /// Additional details (JSON format)
    /// </summary>
    public string? DetailsJson { get; set; }
    
    public DateTime DetectedAt { get; set; }
    
    public DateTime? ResolvedAt { get; set; }
    
    public string? ResolvedBy { get; set; }
}
