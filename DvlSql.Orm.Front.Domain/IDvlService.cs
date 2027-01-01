namespace DvlSql.Orm.Front.Domain;

public interface IDvlService<TModel, TId>
    where TModel : DvlSqlEntityBase
{
    [Post("/Get/List")]
    Task<List<TModel>> GetListAsync(DvlQueryList queryList);

    [Post("/Get/ById")]
    Task<TModel> GetByIdAsync(DvlQueryById<TId> query);

    [Post("/Get/ByIds")]
    Task<List<TModel>> GetByIdsAsync(DvlQueryByIds<TId> query);

    [Post("/Add")]
    Task AddAsync(DvlCommand<TModel> command);

    [Post("/Add/Range")]
    Task AddRangeAsync(DvlRangeCommand<TModel> command);

    [Put("/Update")]
    Task UpdateAsync(DvlCommand<TModel> command);

    [Put("/Update/Range")]
    Task UpdateRangeAsync(DvlRangeCommand<TModel> command);

    // Refit sends the command in the body by itself only for POST, PUT and PATCH
    [Delete("/Remove")]
    Task DeleteAsync([Body] DvlCommand<TModel> command);

    [Delete("/Remove/Range")]
    Task DeleteRangeAsync([Body] DvlRangeCommand<TModel> command);
}