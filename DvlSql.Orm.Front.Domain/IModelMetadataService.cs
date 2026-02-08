namespace DvlSql.Orm.Front.Domain;

public interface IModelMetadataService
{
    ModelMetadata? GetMetadata(Type entityType);
    ModelMetadata? GetMetadata<TEntity>() where TEntity : DvlSqlEntityBase;
    IEnumerable<ModelMetadata> GetAllMetadata();
    bool HasMetadata(Type entityType);
}