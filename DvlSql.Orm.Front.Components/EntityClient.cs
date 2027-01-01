using System.Net;
using Dvali.Orm.Extensions;
using DvlSql.Orm.Front.Domain;
using Refit;

namespace DvlSql.Orm.Front.Components;

/// <summary>
/// Service of a model known only at run time, for foreign keys and included models
/// </summary>
internal interface IEntityClient
{
    Task<DvlSqlEntityBase?> GetByIdAsync(object id);

    /// <summary>
    /// Rows with the text in any text column, or with this Id. Without the text the first rows
    /// </summary>
    Task<List<DvlSqlEntityBase>> SearchAsync(string? text, int count);

    Task UpdateAsync(IEnumerable<DvlSqlEntityBase> entities);
}

internal class EntityClient<TModel, TId>(IDvlService<TModel, TId> service) : IEntityClient
    where TModel : DvlSqlEntityBase
{
    public async Task<DvlSqlEntityBase?> GetByIdAsync(object id) => await service.FindByIdAsync((TId)id, []);

    public async Task<List<DvlSqlEntityBase>> SearchAsync(string? text, int count)
    {
        var filter = string.IsNullOrWhiteSpace(text) ? EntityClients.GetMatchAllFilter<TId>() : GetSearchFilter(text.Trim());
        if (filter == null)
            return [];

        return [..await service.GetListAsync(new DvlQueryList { Filter = filter, PageIndex = 0, PageSize = count })];
    }

    public Task UpdateAsync(IEnumerable<DvlSqlEntityBase> entities)
    {
        var models = entities.Cast<TModel>().ToList();

        return models.Count == 1
            ? service.UpdateAsync(new DvlCommand<TModel> { Entity = models[0] })
            : service.UpdateRangeAsync(new DvlRangeCommand<TModel> { Entities = models });
    }

    private static IDvlFilter? GetSearchFilter(string text)
    {
        List<IDvlFilter> filters = EntityTypes.GetTextColumns(typeof(TModel))
            .Select(IDvlFilter (p) => new DvlPatternStringFilter(null, $"%{text}%", PropertyHelpers.GetPropertyName(p) ?? p.Name))
            .ToList();
        if (typeof(TId) != typeof(string) && ValueText.TryParse(typeof(TId), text, out object? id))
            filters.Add(new DvlExactMatchFilter<TId>(nameof(DvlSqlEntityBase<TId>.Id)) { Exact = (TId)id! });

        return filters.Count switch
        {
            0 => null,
            1 => filters[0],
            _ => new DvlOrFilter(filters)
        };
    }
}

internal static class EntityClients
{
    /// <summary>
    /// Returns null when the app has no service for the model
    /// </summary>
    public static IEntityClient? Find(IServiceProvider services, Type modelType)
    {
        if (EntityTypes.GetIdType(modelType) is not { } idType
            || services.GetService(typeof(IDvlService<,>).MakeGenericType(modelType, idType)) is not { } service)
            return null;

        return (IEntityClient)Activator.CreateInstance(
            typeof(EntityClient<,>).MakeGenericType(modelType, idType), service)!;
    }

    public static async Task<TModel?> FindByIdAsync<TModel, TId>(this IDvlService<TModel, TId> service, TId id,
        List<string> includes)
        where TModel : DvlSqlEntityBase
    {
        try
        {
            return await service.GetByIdAsync(new DvlQueryById<TId> { Id = id, Includes = includes });
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.NoContent)
        {
            // The API answers with an empty body when there is no such row
            return null;
        }
    }

    /// <summary>
    /// The API requires a filter and fails on an empty one, so "no filter" is a condition true for every Id
    /// </summary>
    public static IDvlFilter GetMatchAllFilter<TId>()
    {
        const string id = nameof(DvlSqlEntityBase<TId>.Id);

        return default(TId) switch
        {
            int => new DvlRangeFilter<int>(id, st: int.MinValue),
            long => new DvlRangeFilter<long>(id, st: long.MinValue),
            Guid => new DvlAndFilter([new DvlExactMatchFilter<Guid>(id)]) { Not = true },
            _ when typeof(TId) == typeof(string) => new DvlPatternStringFilter(null, "%", id),
            _ => throw new NotSupportedException($"Id type is not supported: {typeof(TId).Name}")
        };
    }
}
