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

    [Delete("/Remove")]
    Task DeleteAsync(DvlCommand<TModel> command);

    [Delete("/Remove/Range")]
    Task DeleteRangeAsync(DvlRangeCommand<TModel> command);
}