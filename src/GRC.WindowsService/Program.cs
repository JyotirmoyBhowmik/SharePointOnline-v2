using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Configuration;
using Serilog;
using GRC.Infrastructure.Data;
using GRC.Infrastructure.Authentication;
using GRC.Infrastructure.GraphClient;
using GRC.Modules.Jobs.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Graph;

namespace GRC.WindowsService;

public class Program
{
    public static async Task Main(string[] args)
    {
        // Configure Serilog
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.Console()
            .WriteTo.File("C:\\GRC\\logs\\service-.txt", rollingInterval: RollingInterval.Day)
            .CreateLogger();

        try
        {
            Log.Information("Starting SharePoint GRC Windows Service");

            var builder = Host.CreateDefaultBuilder(args)
                .UseWindowsService(options =>
                {
                    options.ServiceName = "SharePoint GRC Background Service";
                })
                .UseSerilog()
                .ConfigureServices((context, services) =>
                {
                    var configuration = context.Configuration;

                    // Database
                    services.AddDbContext<GrcDbContext>(options =>
                        options.UseNpgsql(configuration.GetConnectionString("GrcDatabase")));

                    // Authentication
                    services.AddSingleton<CertificateAuthProvider>();

                    // Graph Client
                    services.AddSingleton<ResilienceGraphClientFactory>();
                    services.AddSingleton<GraphServiceClient>(sp =>
                    {
                        var factory = sp.GetRequiredService<ResilienceGraphClientFactory>();
                        return factory.CreateClient();
                    });

                    // Module services
                    services.AddScoped<GRC.Modules.Discovery.Services.TenantScanService>();
                    services.AddScoped<GRC.Modules.Discovery.Services.DriveDeepScanService>();
                    services.AddScoped<GRC.Modules.RBAC.Services.PermissionFlattenerService>();
                    services.AddScoped<GRC.Modules.RBAC.Services.GroupExpansionService>();
                    services.AddScoped<GRC.Modules.Audit.Services.AuditSubscriptionService>();
                    services.AddScoped<GRC.Modules.Audit.Services.AuditIngestionService>();

                    // Hangfire
                    services.AddHangfireServices(configuration);

                    // Hosted service
                    services.AddHostedService<Worker>();
                });

            var host = builder.Build();

            // Register recurring jobs
            HangfireConfiguration.RegisterRecurringJobs(host.Services.GetRequiredService<IConfiguration>());

            await host.RunAsync();
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Service terminated unexpectedly");
            throw;
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }
}
