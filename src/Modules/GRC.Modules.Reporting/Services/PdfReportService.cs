using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Microsoft.Extensions.Logging;

namespace GRC.Modules.Reporting.Services;

/// <summary>
/// Generates PDF reports using QuestPDF
/// </summary>
public class PdfReportService
{
    private readonly ILogger<PdfReportService> _logger;

    public PdfReportService(ILogger<PdfReportService> logger)
    {
        _logger = logger;
        
        // Configure QuestPDF license
        QuestPDF.Settings.License = LicenseType.Community; // Change to Enterprise for production
    }

    /// <summary>
    /// Generates a permission matrix PDF report
    /// </summary>
    public byte[] GeneratePermissionReport(PermissionReportData data)
    {
        _logger.LogInformation("Generating permission report for {Count} items", data.Permissions.Count);

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(30);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontSize(10).FontFamily("Arial"));

                page.Header().Element(ComposeHeader);
                page.Content().Element(container => ComposeContent(container, data));
                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("Page ");
                    x.CurrentPageNumber();
                    x.Span(" of ");
                    x.TotalPages();
                    x.Span(" | Generated: " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm UTC"));
                });
            });
        });

        return document.GeneratePdf();
    }

    void ComposeHeader(IContainer container)
    {
        container.Row(row =>
        {
            row.RelativeItem().Column(column =>
            {
                column.Item().Text("SharePoint GRC Platform").FontSize(20).Bold().FontColor(Colors.Blue.Darken2);
                column.Item().Text("Permission Audit Report").FontSize(14).FontColor(Colors.Grey.Darken1);
            });

            row.ConstantItem(120).AlignRight().Column(column =>
            {
                column.Item().Text("CONFIDENTIAL").FontSize(10).Bold().FontColor(Colors.Red.Medium);
                column.Item().Text(DateTime.UtcNow.ToString("yyyy-MM-dd")).FontSize(9);
            });
        });
    }

    void ComposeContent(IContainer container, PermissionReportData data)
    {
        container.PaddingVertical(20).Column(column =>
        {
            column.Spacing(10);

            // Summary section
            column.Item().Element(container => ComposeSummary(container, data));

            // Permissions table
            column.Item().Element(container => ComposePermissionsTable(container, data));
        });
    }

    void ComposeSummary(IContainer container, PermissionReportData data)
    {
        container.Background(Colors.Grey.Lighten3).Padding(10).Column(column =>
        {
            column.Item().Text("Report Summary").FontSize(14).Bold();
            column.Item().Text($"Total Sites: {data.TotalSites}");
            column.Item().Text($"Total Permissions: {data.Permissions.Count}");
            column.Item().Text($"High Risk Violations: {data.HighRiskCount}");
        });
    }

    void ComposePermissionsTable(IContainer container, PermissionReportData data)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(3); // Site URL
                columns.RelativeColumn(2); // Item Path
                columns.RelativeColumn(2); // User
                columns.RelativeColumn(1); // Permission Level
                columns.RelativeColumn(2); // Granted Via
            });

            // Header
            table.Header(header =>
            {
                header.Cell().Element(CellStyle).Background(Colors.Blue.Darken2).Text("Site URL").FontColor(Colors.White).Bold();
                header.Cell().Element(CellStyle).Background(Colors.Blue.Darken2).Text("Item Path").FontColor(Colors.White).Bold();
                header.Cell().Element(CellStyle).Background(Colors.Blue.Darken2).Text("User").FontColor(Colors.White).Bold();
                header.Cell().Element(CellStyle).Background(Colors.Blue.Darken2).Text("Permission").FontColor(Colors.White).Bold();
                header.Cell().Element(CellStyle).Background(Colors.Blue.Darken2).Text("Granted Via").FontColor(Colors.White).Bold();
            });

            // Data rows
            foreach (var permission in data.Permissions.Take(1000)) // Limit to prevent huge PDFs
            {
                table.Cell().Element(CellStyle).Text(permission.SiteUrl);
                table.Cell().Element(CellStyle).Text(permission.ItemPath);
                table.Cell().Element(CellStyle).Text(permission.UserEmail);
                table.Cell().Element(CellStyle).Text(permission.PermissionLevel);
                table.Cell().Element(CellStyle).Text(permission.GrantedVia);
            }
        });
    }

    static IContainer CellStyle(IContainer container)
    {
        return container.Border(1).BorderColor(Colors.Grey.Lighten2).Padding(5);
    }
}

public class PermissionReportData
{
    public int TotalSites { get; set; }
    public int HighRiskCount { get; set; }
    public required List<PermissionEntry> Permissions { get; set; }
}

public class PermissionEntry
{
    public required string SiteUrl { get; set; }
    public required string ItemPath { get; set; }
    public required string UserEmail { get; set; }
    public required string PermissionLevel { get; set; }
    public required string GrantedVia { get; set; }
}
