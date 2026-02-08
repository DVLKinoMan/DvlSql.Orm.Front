using System.Reflection;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DvlSql.Orm.Front;

public class ModelMetadataCacheWarmupService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ModelMetadataCacheWarmupService> _logger;

    public ModelMetadataCacheWarmupService(
        IServiceProvider serviceProvider,
        ILogger<ModelMetadataCacheWarmupService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Starting entity metadata cache warmup...");

        await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken); // Small delay to ensure services are ready

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var metadataService = scope.ServiceProvider.GetRequiredService<ModelMetadataService>();

            // Get all assemblies that contain entities
            var assemblies = new[]
            {
                Assembly.GetExecutingAssembly(), // Current assembly
                // Add other assemblies that contain your entities
                // typeof(SomeOtherEntity).Assembly
            };

            metadataService.Initialize(assemblies);

            // Optional: Cache in IMemoryCache for additional access patterns
            var memoryCache = scope.ServiceProvider.GetService<IMemoryCache>();
            if (memoryCache != null)
            {
                foreach (var metadata in metadataService.GetAllMetadata())
                {
                    var cacheKey = $"entity-metadata:{metadata.EntityName}";
                    memoryCache.Set(cacheKey, metadata, TimeSpan.FromDays(1));
                    _logger.LogDebug("Cached metadata for {EntityName} in IMemoryCache", metadata.EntityName);
                }
            }

            _logger.LogInformation("Entity metadata cache warmup completed successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to warm up entity metadata cache.");
        }
    }
}