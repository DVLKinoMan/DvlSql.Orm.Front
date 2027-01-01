using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Dvali.Orm.Extensions;
using DvlSql.Orm.Front.Domain;

namespace DvlSql.Orm.Front.Components;

/// <summary>
/// Changes of one row which are not saved yet. The row itself is never touched, so they can always be reverted
/// </summary>
public class EntityDraft
{
    private readonly IReadOnlyList<SelectMetadata> _fields;
    private readonly Dictionary<SelectMetadata, string> _texts = [];
    private readonly Dictionary<SelectMetadata, string> _errors = [];
    private DvlSqlEntityBase _original;

    /// <summary>
    /// The row with the changes applied
    /// </summary>
    public DvlSqlEntityBase Current { get; private set; }

    public bool IsNew { get; }

    /// <param name="entity">Row to edit, or an empty one to add</param>
    /// <param name="fields">The only properties which can be changed</param>
    /// <param name="isNew">True to add the row</param>
    public EntityDraft(DvlSqlEntityBase entity, IReadOnlyList<SelectMetadata> fields, bool isNew = false)
    {
        _fields = fields;
        _original = Copy(entity);
        Current = Copy(entity);
        IsNew = isNew;

        // 0 and 01.01.0001 would look like entered values, so a new row starts with empty numbers and dates
        if (isNew)
            foreach (var field in fields.Where(f => !f.IsNullable && f.ValueType.IsValueType
                                                                  && f.ValueType != typeof(bool)
                                                                  && IsDefault(GetValue(entity, f), f.ValueType)))
                _texts[field] = string.Empty;
    }

    public bool HasChanges => _fields.Any(IsChanged);

    // Text which can't be converted to the type of the property is a change too: it must not disappear silently
    public bool IsChanged(SelectMetadata field) =>
        (_texts.TryGetValue(field, out string? text) && (!IsNew || text.Length > 0))
        || !Equals(GetValue(_original, field), GetValue(Current, field));

    public string? GetError(SelectMetadata field) => _errors.GetValueOrDefault(field);

    public object? GetOriginalValue(SelectMetadata field) => GetValue(_original, field);

    /// <summary>
    /// Text for the input: what the user typed, or the value
    /// </summary>
    public string GetText(SelectMetadata field) =>
        _texts.TryGetValue(field, out string? text) ? text : ValueText.ToInput(GetValue(Current, field));

    public void SetText(SelectMetadata field, string? text)
    {
        if (!_fields.Contains(field))
            throw new InvalidOperationException($"{field.DisplayName} can't be changed");

        text ??= string.Empty;
        _texts.Remove(field);
        _errors.Remove(field);

        // Typing the old text again is the same as not changing it, even if the text is less precise than the value
        if (text == ValueText.ToInput(GetValue(_original, field)))
            field.Property.SetValue(Current, GetValue(_original, field));
        else if (ValueText.TryParse(field.ValueType, text, out object? value) && (value != null || field.IsNullable))
        {
            field.Property.SetValue(Current, value);
            Validate(field);
        }
        else
        {
            _texts[field] = text;
            _errors[field] = text.Length == 0 ? "Required" : $"Not a valid {ValueText.GetTypeName(field.ValueType)}";
        }
    }

    public void Revert(SelectMetadata field) => SetText(field, ValueText.ToInput(GetValue(_original, field)));

    public void Revert()
    {
        _texts.Clear();
        _errors.Clear();
        Current = Copy(_original);
    }

    /// <summary>
    /// The row was loaded again: keep the changes but take everything else from the new one
    /// </summary>
    public void Rebase(DvlSqlEntityBase entity)
    {
        var changed = _fields.Where(f => !Equals(GetValue(_original, f), GetValue(Current, f)))
            .Select(f => (f.Property, Value: GetValue(Current, f)))
            .ToList();

        _original = Copy(entity);
        Current = Copy(entity);
        foreach (var (property, value) in changed)
            property.SetValue(Current, value);
    }

    /// <summary>
    /// Checks changed fields, or all of them in a new row
    /// </summary>
    public bool Validate()
    {
        foreach (var field in _fields.Where(f => !_texts.ContainsKey(f) && (IsNew || IsChanged(f))))
            Validate(field);

        foreach (var (field, text) in _texts)
            if (text.Length == 0)
                _errors[field] = "Required";

        return _errors.Count == 0;
    }

    /// <summary>
    /// Everything wrong with the row, for example "Name: Required"
    /// </summary>
    public IEnumerable<string> GetErrors() => _errors.Select(e => $"{e.Key.DisplayName}: {e.Value}");

    /// <summary>
    /// Makes the object to send to the API. It has only the columns of the row, without included models
    /// </summary>
    /// <exception cref="InvalidOperationException">Something not editable was changed</exception>
    public DvlSqlEntityBase ToEntity()
    {
        var columns = GetColumns(Current).ToList();
        var forbidden = columns
            .Where(c => _fields.All(f => f.Property.Name != c.Name)
                        && !Equals(c.GetValue(_original), c.GetValue(Current)))
            .Select(c => c.Name)
            .ToList();
        if (forbidden.Count > 0)
            throw new InvalidOperationException(
                $"Nothing was saved, because these columns are not editable but were changed: {string.Join(", ", forbidden)}");

        var entity = (DvlSqlEntityBase)Activator.CreateInstance(Current.GetType())!;
        foreach (var column in columns)
            column.SetValue(entity, column.GetValue(Current));

        return entity;
    }

    private void Validate(SelectMetadata field)
    {
        object? value = GetValue(Current, field);
        string? error = value is null or "" && !field.IsNullable
            ? "Required"
            : value is string text && field.Property.GetCustomAttribute<SizeAttribute>() is { Size: > 0 } size
                                   && text.Length > size.Size
                ? $"At most {size.Size} characters"
                : field.Property.GetCustomAttributes<ValidationAttribute>()
                    .Select(a => a.GetValidationResult(value, new ValidationContext(Current)
                    {
                        MemberName = field.Property.Name,
                        DisplayName = field.DisplayName
                    })?.ErrorMessage)
                    .FirstOrDefault(e => e != null);

        if (error == null)
            _errors.Remove(field);
        else
            _errors[field] = error;
    }

    private static bool IsDefault(object? value, Type type) => Equals(value, Activator.CreateInstance(type));

    private static object? GetValue(DvlSqlEntityBase entity, SelectMetadata field) => field.Property.GetValue(entity);

    private static IEnumerable<PropertyInfo> GetColumns(DvlSqlEntityBase entity) =>
        entity.GetType().PrimitiveProperties(selectIgnored: true);

    private static DvlSqlEntityBase Copy(DvlSqlEntityBase entity)
    {
        var copy = (DvlSqlEntityBase)Activator.CreateInstance(entity.GetType())!;
        foreach (var property in entity.GetType().GetProperties()
                     .Where(p => p is { CanRead: true, SetMethod.IsPublic: true } && p.GetIndexParameters().Length == 0))
            property.SetValue(copy, property.GetValue(entity));

        return copy;
    }
}
