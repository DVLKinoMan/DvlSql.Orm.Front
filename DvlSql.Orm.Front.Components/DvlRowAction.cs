namespace DvlSql.Orm.Front.Components;

/// <summary>
/// One more button at the end of each row of ComponentListPage
/// </summary>
/// <param name="Title">Shown when pointing at the button</param>
/// <param name="Icon">Name of a Material icon</param>
/// <param name="RunAsync">Called with the row. Returns true when the list has to be loaded again</param>
public record DvlRowAction<TItem>(string Title, string Icon, Func<TItem, Task<bool>> RunAsync);
