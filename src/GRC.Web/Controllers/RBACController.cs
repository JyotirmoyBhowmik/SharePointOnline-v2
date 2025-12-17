using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using GRC.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GRC.Web.Controllers;

[Authorize]
public class RBACController : Controller
{
    private readonly GrcDbContext _dbContext;
    private readonly ILogger<RBACController> _logger;

    public RBACController(GrcDbContext dbContext, ILogger<RBACController> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <summary>
    /// Permission Explorer - "Who has access?" query interface
    /// </summary>
    public IActionResult Index()
    {
        return View();
    }

    /// <summary>
    /// Search for user permissions
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> WhoHasAccess(string userEmail)
    {
        if (string.IsNullOrWhiteSpace(userEmail))
        {
            return View("Index");
        }

        var permissions = await _dbContext.EffectivePermissions
            .Include(p => p.DirectoryObject)
                .ThenInclude(d => d!.Site)
            .Include(p => p.Principal)
            .Where(p => p.Principal != null && p.Principal.Email == userEmail)
            .OrderBy(p => p.DirectoryObject!.Site!.Url)
            .ThenBy(p => p.DirectoryObject!.Path)
            .ToListAsync();

        var model = new UserAccessViewModel
        {
            UserEmail = userEmail,
            TotalAccess = permissions.Count,
            DirectAccess = permissions.Count(p => p.GrantedVia == "Direct"),
            GroupAccess = permissions.Count(p => p.GrantedVia != "Direct"),
            AccessibleItems = permissions.Select(p => new AccessibleItem
            {
                SiteUrl = p.DirectoryObject?.Site?.Url ?? "Unknown",
                ItemPath = p.DirectoryObject?.Path ?? "Unknown",
                ItemType = p.DirectoryObject?.Type ?? "Unknown",
                PermissionLevel = p.PermissionLevel,
                GrantedVia = p.GrantedVia,
                HasBrokenInheritance = p.HasBrokenInheritance
            }).ToList()
        };

        return View("WhoHasAccess", model);
    }

    /// <summary>
    /// View high-risk violations
    /// </summary>
    public async Task<IActionResult> Violations()
    {
        var violations = await _dbContext.InheritanceViolations
            .Where(v => v.ResolvedAt == null)
            .OrderByDescending(v => v.Severity)
            .ThenByDescending(v => v.DetectedAt)
            .Take(100)
            .ToListAsync();

        return View(violations);
    }
}

public class UserAccessViewModel
{
    public required string UserEmail { get; set; }
    public int TotalAccess { get; set; }
    public int DirectAccess { get; set; }
    public int GroupAccess { get; set; }
    public required List<AccessibleItem> AccessibleItems { get; set; }
}

public class AccessibleItem
{
    public required string SiteUrl { get; set; }
    public required string ItemPath { get; set; }
    public required string ItemType { get; set; }
    public required string PermissionLevel { get; set; }
    public required string GrantedVia { get; set; }
    public bool HasBrokenInheritance { get; set; }
}
