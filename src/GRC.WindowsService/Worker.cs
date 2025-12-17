using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GRC.WindowsService;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;

    public Worker(ILogger<Worker> logger)
    {
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("GRC Background Worker started at: {time}", DateTimeOffset.Now);

        while (!stoppingToken.IsCancellationRequested)
        {
            // Hangfire handles all job execution
            // This worker just keeps the service alive
            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
        }

        _logger.LogInformation("GRC Background Worker stopping at: {time}", DateTimeOffset.Now);
    }
}
