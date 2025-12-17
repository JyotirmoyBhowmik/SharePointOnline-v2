namespace GRC.Core.Entities;

/// <summary>
/// Represents a single audit log entry from Office 365 Management Activity API
/// </summary>
public class ActivityLog
{
    public Guid LogId { get; set; }
    
    public DateTime EventTime { get; set; }
    
    public required string Operation { get; set; }
    
    public string? UserId { get; set; }
    
    public string? UserEmail { get; set; }
    
    public string? SiteUrl { get; set; }
    
    public string? ItemPath { get; set; }
    
    public string? ClientIP { get; set; }
    
    /// <summary>
    /// Complete JSON payload from Office 365 API (stored as JSONB in PostgreSQL)
    /// </summary>
    public string? RawDataJson { get; set; }
}
