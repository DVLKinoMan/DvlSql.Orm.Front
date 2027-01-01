namespace DvlSql.Orm.Front.Domain;

public enum DvlOpenIn
{
    /// <summary>Dialog if it is enabled, otherwise page</summary>
    Default,
    Dialog,
    Page
}

/// <summary>
/// How a grid column opens its row
/// </summary>
public enum DvlCellTrigger
{
    None,

    /// <summary>A small button next to the value</summary>
    Button,

    /// <summary>The value itself is a link</summary>
    Link
}

/// <summary>
/// On a model it turns the action on for all its columns, on a property it includes or excludes one column.
/// Without the attribute on the model only the marked properties take part.
/// When no mode is chosen, a dialog is used
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Property)]
public abstract class DvlActionAttribute(bool value) : Attribute
{
    public bool Value { get; } = value;

    /// <summary>Open in a dialog</summary>
    public bool Dialog { get; set; }

    /// <summary>Open as a separate page</summary>
    public bool Page { get; set; }

    /// <summary>What the button or link opens when both the dialog and the page are enabled</summary>
    public DvlOpenIn OpenIn { get; set; }

    /// <summary>Order in the form or in the details. Only for properties</summary>
    public int Order { get; set; }

    /// <summary>Label, when <see cref="SelectAttribute"/> doesn't give one. Only for properties</summary>
    public string? DisplayName { get; set; }
}

public abstract class DvlRowActionAttribute(bool value) : DvlActionAttribute(value)
{
    /// <summary>Show a button at the end of each row. Only for models</summary>
    public bool RowButton { get; set; } = true;

    /// <summary>Open the row from this column. Only for properties shown in the grid</summary>
    public DvlCellTrigger CellTrigger { get; set; }
}

/// <summary>
/// Existing rows can be changed. Keys are never editable, and properties of included models
/// only with <see cref="IncludeAttribute.Editable"/>
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Property)]
public class EditableAttribute(bool value = true) : DvlRowActionAttribute(value)
{
    /// <summary>Edit cells directly in the grid</summary>
    public bool Inline { get; set; }
}

/// <summary>
/// Rows have details. Properties with <see cref="SelectAttribute"/> are in the details too,
/// including the ones of included models, unless they are marked with [Viewable(false)]
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Property)]
public class ViewableAttribute(bool value = true) : DvlRowActionAttribute(value);

/// <summary>
/// New rows can be added. Properties of included models and generated keys are never filled in
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Property)]
public class AddableAttribute(bool value = true) : DvlActionAttribute(value)
{
    /// <summary>Fill in the new row directly in the grid</summary>
    public bool Inline { get; set; }
}

/// <summary>
/// Rows can be deleted, each one after a confirmation. Included models are not deleted with the row
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public class DeletableAttribute(bool value = true) : Attribute
{
    public bool Value { get; } = value;
}
