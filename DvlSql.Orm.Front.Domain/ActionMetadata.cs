namespace DvlSql.Orm.Front.Domain;

/// <summary>
/// An action (view, edit or add) available for a model: where it opens and which properties it has
/// </summary>
public class ActionMetadata
{
    public bool Inline { get; }
    public bool Dialog { get; }
    public bool Page { get; }

    /// <summary>
    /// There is a form or details to open, not only inline editing
    /// </summary>
    public bool CanOpen => Dialog || Page;

    /// <summary>
    /// Show a button at the end of each row
    /// </summary>
    public bool RowButton { get; }

    public IReadOnlyList<SelectMetadata> Fields { get; private set; }

    private readonly DvlOpenIn _openIn;

    /// <param name="attributes">Attribute of the model or, without it, attributes of the properties</param>
    /// <param name="fields">Properties taking part in the action</param>
    public ActionMetadata(IReadOnlyCollection<DvlActionAttribute> attributes, IReadOnlyList<SelectMetadata> fields)
    {
        Inline = attributes.Any(a => a is EditableAttribute { Inline: true } or AddableAttribute { Inline: true });
        Page = attributes.Any(a => a.Page);
        Dialog = attributes.Any(a => a.Dialog) || (!Inline && !Page);
        RowButton = CanOpen && attributes.OfType<DvlRowActionAttribute>().All(a => a.RowButton);
        Fields = fields;
        _openIn = attributes.Select(a => a.OpenIn).FirstOrDefault(o => o != DvlOpenIn.Default);
    }

    /// <summary>
    /// The same action with fewer properties, null when none is left
    /// </summary>
    public ActionMetadata? Limit(Func<SelectMetadata, bool> predicate)
    {
        var fields = Fields.Where(predicate).ToList();
        if (fields.Count == 0 || fields.Count == Fields.Count)
            return fields.Count == 0 ? null : this;

        var limited = (ActionMetadata)MemberwiseClone();
        limited.Fields = fields;
        return limited;
    }

    /// <summary>
    /// Decides between the dialog and the page. A mode which is not enabled is never chosen
    /// </summary>
    public bool OpensPage(DvlOpenIn openIn = DvlOpenIn.Default) =>
        Page && (!Dialog || (openIn == DvlOpenIn.Default ? _openIn : openIn) == DvlOpenIn.Page);
}
