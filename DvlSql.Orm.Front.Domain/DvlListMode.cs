namespace DvlSql.Orm.Front.Domain;

/// <summary>
/// How a list page shows its rows
/// </summary>
public enum DvlListMode
{
    /// <summary>Table with a column for each property</summary>
    Grid,

    /// <summary>Compact items: the picture on the left, everything else on the right</summary>
    List,

    /// <summary>Only pictures, the rest appears on hover. Needs a property with <see cref="ImageAttribute"/></summary>
    Gallery
}
