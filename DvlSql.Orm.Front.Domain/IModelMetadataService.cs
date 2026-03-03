using System.Reflection;

namespace DvlSql.Orm.Front.Domain;

public interface IModelMetadataService
{
    void Initialize(IEnumerable<Assembly> assemblies);
    ModelMetadata? GetMetadata(Type entityType);
    ModelMetadata? GetMetadata<TEntity>() where TEntity : DvlSqlEntityBase;
    IEnumerable<ModelMetadata> GetAllMetadata();
    bool HasMetadata(Type entityType);
}