using Hangfire;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Hangfire.PostgreSql;

namespace GRC.Modules.Jobs.Configuration;

/// <summary>
/// Configures Hangfire for PostgreSQL with multiple queues
/// </summary>
public static class HangfireConfiguration
{
    public static IServiceCollection AddHangfireServices(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("GrcDatabase");
        
        if (string.IsNullOrEmpty(connectionString))
        {
            throw new InvalidOperationException("GrcDatabase connection string not configured");
        }

        services.AddHangfire(config => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(options =>
            {
                options.UseNpgsqlConnection(connectionString);
            }, new PostgreSqlStorageOptions
            {
                SchemaName = "jobs",
                QueuePollInterval = TimeSpan.FromSeconds(15),
                InvisibilityTimeout = TimeSpan.FromMinutes(30),
                DistributedLockTimeout = TimeSpan.FromMinutes(10)
            }));

        // Add Hangfire server with queue configuration
        services.AddHangfireServer(options =>
        {
            options.WorkerCount = Environment.ProcessorCount * 2;
            options.Queues = new[] { "critical", "interactive", "default" };
            options.ServerName = $"{Environment.MachineName}-GrcWorker";
        });

        return services;
    }

    /// <summary>
    /// Registers recurring background jobs
    /// </summary>
    public static void RegisterRecurringJobs(IConfiguration configuration)
    {
        var tenantScanCron = configuration["GrcSettings:TenantScanCron"] ?? "0 2 * * *"; // Daily at 2 AM
        var auditPollingCron = configuration["GrcSettings:AuditPollingCron"] ?? "*/5 * * * *"; // Every 5 minutes
        var permissionSyncCron = configuration["GrcSettings:PermissionSyncCron"] ?? "0 */1 * * *"; // Every hour

        RecurringJob.AddOrUpdate<TenantScanJob>(
            "tenant-scan",
            job => job.ExecuteAsync(CancellationToken.None),
            tenantScanCron,
            new RecurringJobOptions 
            { 
                QueueName = "default",
                TimeZone = TimeZoneInfo.Local
            });

        RecurringJob.AddOrUpdate<AuditPollingJob>(
            "audit-polling",
            job => job.ExecuteAsync(CancellationToken.None),
            auditPollingCron,
            new RecurringJobOptions 
            { 
                QueueName = "critical",
                TimeZone = TimeZoneInfo.Local
            });

        RecurringJob.AddOrUpdate<PermissionSyncJob>(
            "permission-sync",
            job => job.ExecuteAsync(CancellationToken.None),
            permissionSyncCron,
            new RecurringJobOptions 
            { 
                QueueName = "default",
                TimeZone = TimeZoneInfo.Local
            });
    }
}

// Placeholder job classes (to be implemented)
public class TenantScanJob
{
    public async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        // Implementation in separate files
        await Task.CompletedTask;
    }
}

public class AuditPollingJob
{
    public async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
    }
}

public class PermissionSyncJob
{
    public async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
    }
}
