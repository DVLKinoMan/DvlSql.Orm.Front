using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DvlSql.Orm.Front;

internal class ModelMetadataCacheWarmupService(
    IServiceProvider serviceProvider,
    IOptions<DvlSqlOrmFrontOptions> options,
    ILogger<ModelMetadataCacheWarmupService> logger)
    : BackgroundService
{
    private readonly DvlSqlOrmFrontOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Starting entity metadata cache warmup...");

        await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken); // Small delay to ensure services are ready

        try
        {
            using var scope = serviceProvider.CreateScope();
            var metadataService = scope.ServiceProvider.GetRequiredService<ModelMetadataService>();

            metadataService.Initialize(_options.AssembliesToScan);
            
            logger.LogInformation("Entity metadata cache warmup completed successfully.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to warm up entity metadata cache.");
        }
    }
}