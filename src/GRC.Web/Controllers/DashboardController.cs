using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using GRC.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GRC.Web.Controllers;

[Authorize]
public class DashboardController : Controller
{
    private readonly GrcDbContext _dbContext;
    private readonly ILogger<DashboardController> _logger;

    public DashboardController(GrcDbContext dbContext, ILogger<DashboardController> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<IActionResult> Index()
    {
        var model = new DashboardViewModel
        {
            TotalSites = await _dbContext.Sites.CountAsync(),
            TotalDirectoryObjects = await _dbContext.DirectoryObjects.CountAsync(),
            TotalPermissions = await _dbContext.EffectivePermissions.CountAsync(),
            HighRiskViolations = await _dbContext.InheritanceViolations
                .Where(v => v.Severity == "High" && v.ResolvedAt == null)
                .CountAsync(),
            RecentAuditLogs = await _dbContext.ActivityLogs
                .OrderByDescending(log => log.EventTime)
                .Take(10)
                .Select(log => new AuditLogSummary
                {
                    EventTime = log.EventTime,
                    Operation = log.Operation,
                    UserEmail = log.UserEmail,
                    SiteUrl = log.SiteUrl
                })
                .ToListAsync()
        };

        return View(model);
    }
}

public class DashboardViewModel
{
    public int TotalSites { get; set; }
    public int TotalDirectoryObjects { get; set; }
    public int TotalPermissions { get; set; }
    public int HighRiskViolations { get; set; }
    public List<AuditLogSummary> RecentAuditLogs { get; set; } = new();
}

public class AuditLogSummary
{
    public DateTime EventTime { get; set; }
    public string? Operation { get; set; }
    public string? UserEmail { get; set; }
    public string? SiteUrl { get; set; }
}
