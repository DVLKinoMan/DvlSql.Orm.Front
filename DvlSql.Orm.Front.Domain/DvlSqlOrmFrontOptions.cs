using System.Reflection;

namespace DvlSql.Orm.Front.Domain;

public class DvlSqlOrmFrontOptions
{
    public string GatewayAddress { get; set; } = null!;
    public List<Assembly> AssembliesToScan { get; } = [];

    /// <summary>
    /// Add to your configuration with this section name to read it
    /// </summary>
    public static string SectionName => "DvlSqlOrmFrontOptions";
}