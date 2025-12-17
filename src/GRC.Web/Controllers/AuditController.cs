using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using GRC.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace GRC.Web.Controllers;

[Authorize]
public class AuditController : Controller
{
    private readonly GrcDbContext _dbContext;
    private readonly ILogger<AuditController> _logger;

    public AuditController(GrcDbContext dbContext, ILogger<AuditController> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <summary>
    /// Forensic search interface
    /// </summary>
    public IActionResult Index()
    {
        return View();
    }

    /// <summary>
    /// Search audit logs
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Search(AuditSearchCriteria criteria)
    {
        if (!ModelState.IsValid)
        {
            return View("Index");
        }

        var query = _dbContext.ActivityLogs.AsQueryable();

        // Apply filters
        if (criteria.StartDate.HasValue)
            query = query.Where(log => log.EventTime >= criteria.StartDate.Value);

        if (criteria.EndDate.HasValue)
            query = query.Where(log => log.EventTime <= criteria.EndDate.Value);

        if (!string.IsNullOrEmpty(criteria.Operation))
            query = query.Where(log => log.Operation.Contains(criteria.Operation));

        if (!string.IsNullOrEmpty(criteria.UserEmail))
            query = query.Where(log => log.UserEmail != null && log.UserEmail.Contains(criteria.UserEmail));

        if (!string.IsNullOrEmpty(criteria.SiteUrl))
            query = query.Where(log => log.SiteUrl != null && log.SiteUrl.Contains(criteria.SiteUrl));

        if (!string.IsNullOrEmpty(criteria.ClientIP))
            query = query.Where(log => log.ClientIP != null && log.ClientIP.Contains(criteria.ClientIP));

        var results = await query
            .OrderByDescending(log => log.EventTime)
            .Take(1000) // Safety limit
            .Select(log => new AuditLogResult
            {
                LogId = log.LogId,
                EventTime = log.EventTime,
                Operation = log.Operation,
                UserEmail = log.UserEmail ?? "Unknown",
                SiteUrl = log.SiteUrl ?? "",
                ItemPath = log.ItemPath ?? "",
                ClientIP = log.ClientIP ?? "",
                RawDataJson = log.RawDataJson ?? "{}"
            })
            .ToListAsync();

        var model = new AuditSearchViewModel
        {
            Criteria = criteria,
            Results = results,
            TotalResults = results.Count
        };

        return View("Search", model);
    }

    /// <summary>
    /// View detailed audit log entry
    /// </summary>
    public async Task<IActionResult> Details(Guid id)
    {
        var log = await _dbContext.ActivityLogs.FindAsync(id);

        if (log == null)
        {
            return NotFound();
        }

        // Pretty-print JSON
        var jsonOptions = new JsonSerializerOptions { WriteIndented = true };
        var formattedJson = string.Empty;

        if (!string.IsNullOrEmpty(log.RawDataJson))
        {
            try
            {
                var jsonDocument = JsonDocument.Parse(log.RawDataJson);
                formattedJson = JsonSerializer.Serialize(jsonDocument, jsonOptions);
            }
            catch
            {
                formattedJson = log.RawDataJson;
            }
        }

        ViewBag.FormattedJson = formattedJson;

        return View(log);
    }
}

public class AuditSearchCriteria
{
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string? Operation { get; set; }
    public string? UserEmail { get; set; }
    public string? SiteUrl { get; set; }
    public string? ClientIP { get; set; }
}

public class AuditSearchViewModel
{
    public required AuditSearchCriteria Criteria { get; set; }
    public required List<AuditLogResult> Results { get; set; }
    public int TotalResults { get; set; }
}

public class AuditLogResult
{
    public Guid LogId { get; set; }
    public DateTime EventTime { get; set; }
    public required string Operation { get; set; }
    public required string UserEmail { get; set; }
    public required string SiteUrl { get; set; }
    public required string ItemPath { get; set; }
    public required string ClientIP { get; set; }
    public required string RawDataJson { get; set; }
}
