using ClosedXML.Excel;
using Microsoft.Extensions.Logging;
using GRC.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GRC.Modules.Reporting.Services;

/// <summary>
/// Generates Excel exports using ClosedXML
/// </summary>
public class ExcelExportService
{
    private readonly GrcDbContext _dbContext;
    private readonly ILogger<ExcelExportService> _logger;

    public ExcelExportService(GrcDbContext dbContext, ILogger<ExcelExportService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <summary>
    /// Exports all permissions to Excel workbook
    /// </summary>
    public async Task<byte[]> ExportAllPermissionsAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Exporting all permissions to Excel");

        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("Permissions");

        // Headers
        worksheet.Cell(1, 1).Value = "Site URL";
        worksheet.Cell(1, 2).Value = "Object Path";
        worksheet.Cell(1, 3).Value = "User Email";
        worksheet.Cell(1, 4).Value = "Display Name";
        worksheet.Cell(1, 5).Value = "Permission Level";
        worksheet.Cell(1, 6).Value = "Granted Via";
        worksheet.Cell(1, 7).Value = "Broken Inheritance";
        worksheet.Cell(1, 8).Value = "Detected At";

        // Style headers
        var headerRange = worksheet.Range(1, 1, 1, 8);
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = XLColor.LightBlue;
        headerRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thick;

        // Stream data from database
        var row = 2;
        var batchSize = 1000;
        var skip = 0;

        while (true)
        {
            var permissions = await _dbContext.EffectivePermissions
                .Include(p => p.Principal)
                .Include(p => p.DirectoryObject)
                    .ThenInclude(d => d!.Site)
                .OrderBy(p => p.SiteId)
                .Skip(skip)
                .Take(batchSize)
                .ToListAsync(cancellationToken);

            if (!permissions.Any())
                break;

            foreach (var permission in permissions)
            {
                worksheet.Cell(row, 1).Value = permission.DirectoryObject?.Site?.Url ?? "Unknown";
                worksheet.Cell(row, 2).Value = permission.DirectoryObject?.Path ?? "Unknown";
                worksheet.Cell(row, 3).Value = permission.Principal?.Email ?? "Unknown";
                worksheet.Cell(row, 4).Value = permission.Principal?.DisplayName ?? "Unknown";
                worksheet.Cell(row, 5).Value = permission.PermissionLevel;
                worksheet.Cell(row, 6).Value = permission.GrantedVia;
                worksheet.Cell(row, 7).Value = permission.HasBrokenInheritance ? "Yes" : "No";
                worksheet.Cell(row, 8).Value = permission.DetectedAt.ToString("yyyy-MM-dd HH:mm");

                row++;
            }

            skip += batchSize;

            _logger.LogInformation("Exported {Count} permissions ({Total} total)", permissions.Count, row - 2);
        }

        // Auto-fit columns
        worksheet.Columns().AdjustToContents();

        // Add filters
        worksheet.RangeUsed().SetAutoFilter();

        // Freeze header row
        worksheet.SheetView.FreezeRows(1);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        
        _logger.LogInformation("Excel export complete: {Rows} rows", row - 2);

        return stream.ToArray();
    }

    /// <summary>
    /// Exports audit logs to Excel
    /// </summary>
    public async Task<byte[]> ExportAuditLogsAsync(
        DateTime? startDate = null,
        DateTime? endDate = null,
        string? operation = null,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Exporting audit logs to Excel");

        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("Audit Logs");

        // Headers
        worksheet.Cell(1, 1).Value = "Event Time";
        worksheet.Cell(1, 2).Value = "Operation";
        worksheet.Cell(1, 3).Value = "User Email";
        worksheet.Cell(1, 4).Value = "Site URL";
        worksheet.Cell(1, 5).Value = "Item Path";
        worksheet.Cell(1, 6).Value = "Client IP";

        // Style headers
        var headerRange = worksheet.Range(1, 1, 1, 6);
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = XLColor.LightGreen;

        // Build query
        var query = _dbContext.ActivityLogs.AsQueryable();

        if (startDate.HasValue)
            query = query.Where(log => log.EventTime >= startDate.Value);

        if (endDate.HasValue)
            query = query.Where(log => log.EventTime <= endDate.Value);

        if (!string.IsNullOrEmpty(operation))
            query = query.Where(log => log.Operation == operation);

        var logs = await query
            .OrderByDescending(log => log.EventTime)
            .Take(100000) // Safety limit
            .ToListAsync(cancellationToken);

        // Populate data
        var row = 2;
        foreach (var log in logs)
        {
            worksheet.Cell(row, 1).Value = log.EventTime.ToString("yyyy-MM-dd HH:mm:ss");
            worksheet.Cell(row, 2).Value = log.Operation;
            worksheet.Cell(row, 3).Value = log.UserEmail ?? "";
            worksheet.Cell(row, 4).Value = log.SiteUrl ?? "";
            worksheet.Cell(row, 5).Value = log.ItemPath ?? "";
            worksheet.Cell(row, 6).Value = log.ClientIP ?? "";
            row++;
        }

        worksheet.Columns().AdjustToContents();
        worksheet.RangeUsed().SetAutoFilter();
        worksheet.SheetView.FreezeRows(1);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);

        _logger.LogInformation("Audit log export complete: {Rows} rows", logs.Count);

        return stream.ToArray();
    }
}
