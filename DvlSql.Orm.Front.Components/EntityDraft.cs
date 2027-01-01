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

    // Rows chosen for foreign keys, to show them even when the model has no property for them
    private readonly Dictionary<SelectMetadata, DvlSqlEntityBase> _chosen = [];
    private DvlSqlEntityBase _original;

    // Properties of included models are compared with this one. It differs from the original after another
    // country is chosen: its name is not the same as before, but nobody edited it
    private DvlSqlEntityBase _base;

    /// <summary>
    /// The row with the changes applied
    /// </summary>
    public DvlSqlEntityBase Current { get; private set; }

    public bool IsNew { get; }

    /// <summary>
    /// True after a new row is added
    /// </summary>
    public bool IsAdded { get; private set; }

    /// <param name="entity">Row to edit, or an empty one to add</param>
    /// <param name="fields">The only properties which can be changed</param>
    /// <param name="isNew">True to add the row</param>
    public EntityDraft(DvlSqlEntityBase entity, IReadOnlyList<SelectMetadata> fields, bool isNew = false)
    {
        _fields = fields;
        _original = Copy(entity);
        _base = Copy(entity);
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

    /// <summary>
    /// Properties which are changed and not saved yet
    /// </summary>
    public IEnumerable<SelectMetadata> Changes => _fields.Where(IsChanged);

    /// <summary>
    /// The row itself is changed, not only its included models
    /// </summary>
    public bool HasOwnChanges => _fields.Any(f => f.Parents.Count == 0 && IsChanged(f));

    // Text which can't be converted to the type of the property is a change too: it must not disappear silently
    public bool IsChanged(SelectMetadata field) =>
        (_texts.TryGetValue(field, out string? text) && (!IsNew || text.Length > 0))
        || !IsSame(GetValue(GetBase(field), field), GetValue(Current, field));

    public string? GetError(SelectMetadata field) => _errors.GetValueOrDefault(field);

    /// <summary>
    /// Text for the input: what the user typed, or the value
    /// </summary>
    public string GetText(SelectMetadata field) =>
        _texts.TryGetValue(field, out string? text) ? text : ValueText.ToInput(GetValue(Current, field));

    /// <summary>
    /// Text to show when the field is not being edited
    /// </summary>
    public string Format(SelectMetadata field) =>
        _texts.TryGetValue(field, out string? text) ? text
        : _chosen.TryGetValue(field, out var chosen) ? EntityTypes.GetText(chosen)
        : ValueText.Format(Current, field);

    /// <summary>
    /// The row as it was before the changes of this property
    /// </summary>
    public DvlSqlEntityBase GetSaved(SelectMetadata field) => GetBase(field);

    public string FormatOriginal(SelectMetadata field) => ValueText.Format(GetBase(field), field);

    public void SetText(SelectMetadata field, string? text)
    {
        var owner = GetEditableOwner(field);
        text ??= string.Empty;
        object? saved = GetValue(GetBase(field), field);

        // Typing the old text again is the same as not changing it, even if the text is less precise than the value
        if (text == ValueText.ToInput(saved))
            SetValue(field, owner, saved, null);
        else if (ValueText.TryParse(field.ValueType, text, out object? value) && (value != null || field.IsNullable))
        {
            SetValue(field, owner, value, null);
            Validate(field);
        }
        else
        {
            _texts[field] = text;
            _errors[field] = text.Length == 0 ? "Required" : $"Not a valid {ValueText.GetTypeName(field.ValueType)}";
        }
    }

    /// <summary>
    /// Row which the foreign key points to now, when it is known
    /// </summary>
    public DvlSqlEntityBase? GetReference(SelectMetadata field)
    {
        var reference = _chosen.GetValueOrDefault(field)
                        ?? (field.GetOwner(Current) is { } owner
                            ? field.Navigation?.GetValue(owner) as DvlSqlEntityBase
                            : null);

        return Equals(EntityTypes.GetId(reference), GetValue(Current, field)) ? reference : null;
    }

    public object? GetReferenceId(SelectMetadata field) =>
        _texts.ContainsKey(field) ? null : GetValue(Current, field);

    /// <summary>
    /// Points the foreign key to another row, or to nothing
    /// </summary>
    public void SetReference(SelectMetadata field, DvlSqlEntityBase? reference)
    {
        var owner = GetEditableOwner(field);
        if (reference == null && !field.IsNullable)
        {
            _texts[field] = string.Empty;
            _errors[field] = "Required";
            return;
        }

        SetValue(field, owner, EntityTypes.GetId(reference), reference);
        if (reference != null)
            _chosen[field] = reference;
        Validate(field);
    }

    /// <param name="field">Property with [Image]</param>
    /// <param name="value">Text or bytes, null to remove the image</param>
    public void SetImage(SelectMetadata field, object? value)
    {
        SetValue(field, GetEditableOwner(field), value, null);
        Validate(field);
    }

    public void Revert(SelectMetadata field) => SetText(field, ValueText.ToInput(GetValue(GetBase(field), field)));

    public void Revert()
    {
        _texts.Clear();
        _errors.Clear();
        _chosen.Clear();
        _base = Copy(_original);
        Current = Copy(_original);
    }

    /// <summary>
    /// The row was loaded again: keep the changes but take everything else from the new one
    /// </summary>
    public void Rebase(DvlSqlEntityBase entity)
    {
        var changed = _fields
            .Where(f => !IsSame(GetValue(GetBase(f), f), GetValue(Current, f)))
            .OrderBy(f => f.Parents.Count)
            .Select(f => (Field: f, Value: GetValue(Current, f), OwnerId: EntityTypes.GetId(f.GetOwner(Current)),
                Reference: GetReference(f)))
            .ToList();

        _original = Copy(entity);
        _base = Copy(entity);
        Current = Copy(entity);
        foreach (var (field, value, ownerId, reference) in changed)
            // The row can point to another country now, changes of the old one don't belong to it
            if (field.GetOwner(Current) is { } owner
                && (field.Parents.Count == 0 || Equals(EntityTypes.GetId(owner), ownerId)))
            {
                string? error = GetError(field);
                SetValue(field, owner, value, reference);
                if (reference != null)
                    _chosen[field] = reference;
                if (error != null)
                    _errors[field] = error;
            }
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
    public DvlSqlEntityBase ToEntity() =>
        ToEntity(Current, _original, _fields.Where(f => f.Parents.Count == 0));

    /// <summary>
    /// Changed included models, they are saved with their own services
    /// </summary>
    /// <exception cref="InvalidOperationException">Something not editable was changed</exception>
    internal IEnumerable<IncludedChange> GetIncludedChanges() =>
        from field in _fields
        where field.Parents.Count > 0
        group field by string.Join('.', field.Parents.Select(p => p.Name))
        into fields
        let owner = fields.First().GetOwner(Current)
        let saved = fields.First().GetOwner(_base)
        where owner != null && saved != null
        let entity = ToEntity(owner, saved, fields)
        let changed = fields.Where(IsChanged).Select(f => f.Property).ToList()
        where changed.Count > 0
        select new IncludedChange(entity, changed);

    /// <summary>
    /// The row is saved, so its values are not changes anymore
    /// </summary>
    internal void AcceptOwnChanges()
    {
        IsAdded = IsNew;
        foreach (var field in _fields.Where(f => f.Parents.Count == 0))
        {
            field.Property.SetValue(_original, GetValue(Current, field));
            field.Navigation?.SetValue(_original, field.Navigation.GetValue(Current));
        }
    }

    /// <summary>
    /// Included models are saved
    /// </summary>
    internal void AcceptIncludedChanges()
    {
        foreach (var field in _fields.Where(f => f.Parents.Count > 0))
            if (field.GetOwner(_base) is { } owner)
                field.Property.SetValue(owner, GetValue(Current, field));
    }

    private DvlSqlEntityBase GetBase(SelectMetadata field) => field.Parents.Count == 0 ? _original : _base;

    private DvlSqlEntityBase GetEditableOwner(SelectMetadata field) =>
        _fields.Contains(field) && field.GetOwner(Current) is { } owner
            ? owner
            : throw new InvalidOperationException($"{field.DisplayName} can't be changed");

    private void SetValue(SelectMetadata field, DvlSqlEntityBase owner, object? value, DvlSqlEntityBase? reference)
    {
        _texts.Remove(field);
        _errors.Remove(field);
        _chosen.Remove(field);
        bool isSame = IsSame(field.Property.GetValue(owner), value);
        field.Property.SetValue(owner, value);
        if (field.Navigation == null || (isSame && reference == null))
            return;

        // Another country was chosen: show it at once and forget the changes of the previous one
        var savedOwner = field.GetOwner(_original);
        if (Equals(EntityTypes.GetId(savedOwner), EntityTypes.GetId(owner))
            && field.Navigation.GetValue(savedOwner) is DvlSqlEntityBase saved && Equals(EntityTypes.GetId(saved), value))
            reference = saved;
        field.Navigation.SetValue(owner, reference);
        if (field.GetOwner(_base) is { } baseOwner)
            field.Navigation.SetValue(baseOwner, reference);
        CopyIncluded(Current);
        CopyIncluded(_base);

        int depth = field.Parents.Count;
        foreach (var inside in _fields.Where(f => f.Parents.Count > depth && f.Parents[depth] == field.Navigation
                                                                       && f.Parents.Take(depth).SequenceEqual(field.Parents)))
        {
            _texts.Remove(inside);
            _errors.Remove(inside);
            _chosen.Remove(inside);
        }
    }

    private void Validate(SelectMetadata field)
    {
        if (field.GetOwner(Current) is not { } owner)
            return;

        object? value = field.Property.GetValue(owner);
        string? error = value is null or "" && !field.IsNullable
            ? "Required"
            : field.IsImage && value is string address && ImageSource.Get(address) == null
                ? "Not an address of an image"
            : value is string text && field.Property.GetCustomAttribute<SizeAttribute>() is { Size: > 0 } size
                                   && text.Length > size.Size
                ? $"At most {size.Size} characters"
                : field.Property.GetCustomAttributes<ValidationAttribute>()
                    .Select(a => a.GetValidationResult(value, new ValidationContext(owner)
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

    private static DvlSqlEntityBase ToEntity(DvlSqlEntityBase current, DvlSqlEntityBase saved,
        IEnumerable<SelectMetadata> editable)
    {
        var editableNames = editable.Select(f => f.Property.Name).ToHashSet();
        var columns = current.GetType().PrimitiveProperties(selectIgnored: true)
            .Concat(current.GetType().GetProperties()
                .Where(p => p.PropertyType == typeof(byte[]) && p.SetMethod is { IsPublic: true }))
            .ToList();
        var forbidden = columns
            .Where(c => !editableNames.Contains(c.Name) && !IsSame(c.GetValue(saved), c.GetValue(current)))
            .Select(c => c.Name)
            .ToList();
        if (forbidden.Count > 0)
            throw new InvalidOperationException(
                $"Nothing was saved, because these columns are not editable but were changed: {string.Join(", ", forbidden)}");

        var entity = (DvlSqlEntityBase)Activator.CreateInstance(current.GetType())!;
        foreach (var column in columns)
            column.SetValue(entity, column.GetValue(current));

        return entity;
    }

    private static bool IsSame(object? first, object? second) =>
        first is byte[] a && second is byte[] b ? a.AsSpan().SequenceEqual(b) : Equals(first, second);

    private static bool IsDefault(object? value, Type type) => Equals(value, Activator.CreateInstance(type));

    private static object? GetValue(DvlSqlEntityBase root, SelectMetadata field) =>
        field.GetOwner(root) is { } owner ? field.Property.GetValue(owner) : null;

    private DvlSqlEntityBase Copy(DvlSqlEntityBase entity)
    {
        var copy = CopyOne(entity);
        CopyIncluded(copy);

        return copy;
    }

    // Editable included models need their own copies: rows of the grid can share them
    private void CopyIncluded(DvlSqlEntityBase root)
    {
        var paths = _fields
            .SelectMany(f => Enumerable.Range(1, f.Parents.Count).Select(n => f.Parents.Take(n).ToList()))
            .DistinctBy(path => string.Join('.', path.Select(p => p.Name)))
            .OrderBy(path => path.Count);
        foreach (var path in paths)
        {
            DvlSqlEntityBase? owner = root;
            foreach (var parent in path.SkipLast(1))
                owner = owner == null ? null : parent.GetValue(owner) as DvlSqlEntityBase;
            if (owner != null && path[^1].GetValue(owner) is DvlSqlEntityBase included)
                path[^1].SetValue(owner, CopyOne(included));
        }
    }

    private static DvlSqlEntityBase CopyOne(DvlSqlEntityBase entity)
    {
        var copy = (DvlSqlEntityBase)Activator.CreateInstance(entity.GetType())!;
        foreach (var property in entity.GetType().GetProperties()
                     .Where(p => p is { CanRead: true, SetMethod.IsPublic: true } && p.GetIndexParameters().Length == 0))
            property.SetValue(copy, property.GetValue(entity));

        return copy;
    }
}

/// <param name="Entity">Included model with the changes, ready to send</param>
/// <param name="Changed">Properties which were changed</param>
internal record IncludedChange(DvlSqlEntityBase Entity, IReadOnlyList<PropertyInfo> Changed);
