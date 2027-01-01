using System.Reflection;
using System.Text.Json;
using Dvali.Orm;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DvlSql.Orm.Front;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddOrmFrontServices(
        this IServiceCollection services,
        IConfiguration configuration,
        params Assembly[] assembliesToScan)
    {
        services.AddOptions<DvlSqlOrmFrontOptions>()
            .Bind(configuration.GetSection(DvlSqlOrmFrontOptions.SectionName))
            .ValidateOnStart();

        var options = GetAndValidateOptions(configuration);

        services.Configure<DvlSqlOrmFrontOptions>(o =>
        {
            foreach (var a in assembliesToScan)
                o.AssembliesToScan.Add(a);
        });
        services.AddSingleton<IModelMetadataService, ModelMetadataService>();
        services.AddRefitClients(options, assembliesToScan);

        return services;
    }

    private static IServiceCollection AddRefitClients(
        this IServiceCollection services,
        DvlSqlOrmFrontOptions options,
        params Assembly[] assembliesToScan)
    {
        var clientTypes = assembliesToScan
            .SelectMany(a => a.GetTypes())
            .Where(t => t.IsInterface &&
                        t.GetInterfaces()
                            .Any(i => i.IsGenericType &&
                                      i.GetGenericTypeDefinition() == typeof(IDvlService<,>)))
            .ToList();

        if (clientTypes.Count == 0)
            return services;

        var refitSettings = new RefitSettings
        {
            ContentSerializer = new SystemTextJsonContentSerializer(
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                    Converters = { new DvlFilterConverter() }
                }
            )
        };

        foreach (var clientType in clientTypes)
        {
            services.AddRefitClient(clientType, refitSettings)
                .ConfigureHttpClient(c =>
                    c.BaseAddress = new Uri(Path.Combine(options.GatewayAddress, GetRefitClientRouteName(clientType))));

            // View, edit and add pages know only the model, so the client is available as IDvlService<,> too
            services.TryAddTransient(
                clientType.GetInterfaces().First(i =>
                    i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IDvlService<,>)),
                provider => provider.GetRequiredService(clientType));
        }

        return services;
    }

    private static string GetRefitClientRouteName(Type refitClientType)
    {
        string name = refitClientType.Name;
        return name.Substring(1, name.IndexOf("Service", StringComparison.Ordinal) - 1)
               ?? throw new InvalidOperationException();
    }

    private static DvlSqlOrmFrontOptions GetAndValidateOptions(IConfiguration configuration)
    {
        var options = configuration.GetSection(DvlSqlOrmFrontOptions.SectionName)
            .Get<DvlSqlOrmFrontOptions>();

        ValidateOptions(options);

        return options!;
    }

    private static void ValidateOptions(DvlSqlOrmFrontOptions? options)
    {
        if (options == null)
            throw new InvalidOperationException(
                $"Configuration section '{DvlSqlOrmFrontOptions.SectionName}' is missing. " +
                $"Please add it to appsettings.json");

        if (string.IsNullOrWhiteSpace(options.GatewayAddress))
            throw new InvalidOperationException(
                $"ConnectionString is required in '{DvlSqlDbContextOptions.SectionName}' configuration section");
    }
}