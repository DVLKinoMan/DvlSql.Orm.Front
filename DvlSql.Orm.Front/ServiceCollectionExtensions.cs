using System.Reflection;
using System.Text.Json;
using Dvali.Orm;
using Microsoft.AspNetCore.Components.Authorization;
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
            foreach (var a in assembliesToScan.Append(typeof(UserModel).Assembly).Distinct())
                o.AssembliesToScan.Add(a);
        });
        services.AddSingleton<IModelMetadataService, ModelMetadataService>();
        services.AddAuthorizationServices(options);
        services.AddRefitClients(options, assembliesToScan);

        return services;
    }

    private static void AddAuthorizationServices(this IServiceCollection services, DvlSqlOrmFrontOptions options)
    {
        const string route = "auth";

        // Signing in needs no token, so this client doesn't have the handler which adds it
        services.AddRefitClient<IAuthorizationService>(GetRefitSettings())
            .ConfigureHttpClient(c => c.BaseAddress = GetAddress(options, route));
        services.AddAuthorizedClient(typeof(IUserService), GetAddress(options, $"{route}/users"), GetRefitSettings());

        services.AddAuthorizationCore();
        services.AddCascadingAuthenticationState();
        services.AddScoped<DvlAuthenticationStateProvider>();
        services.AddScoped<AuthenticationStateProvider>(provider =>
            provider.GetRequiredService<DvlAuthenticationStateProvider>());
    }

    // AddRefitClient creates its handlers in another scope, where they would not find the user of this one
    private static void AddAuthorizedClient(this IServiceCollection services, Type clientType, Uri address, RefitSettings settings)
    {
        services.AddHttpClient();
        services.AddScoped(clientType, provider => RestService.For(clientType,
            new HttpClient(new AuthorizationMessageHandler(
                provider.GetRequiredService<DvlAuthenticationStateProvider>(),
                provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(clientType.FullName!)))
            {
                BaseAddress = address
            }, settings));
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

        var refitSettings = GetRefitSettings();
        foreach (var clientType in clientTypes)
        {
            services.AddAuthorizedClient(clientType, GetAddress(options, GetRefitClientRouteName(clientType)), refitSettings);

            // View, edit and add pages know only the model, so the client is available as IDvlService<,> too
            services.TryAddScoped(
                clientType.GetInterfaces().First(i =>
                    i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IDvlService<,>)),
                provider => provider.GetRequiredService(clientType));
        }

        return services;
    }

    private static RefitSettings GetRefitSettings() => new()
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

    private static Uri GetAddress(DvlSqlOrmFrontOptions options, string route) => new(Path.Combine(options.GatewayAddress, route));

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