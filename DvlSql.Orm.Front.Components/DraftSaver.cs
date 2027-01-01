using DvlSql.Orm.Front.Domain;

namespace DvlSql.Orm.Front.Components;

/// <param name="Error">Null when everything is saved</param>
/// <param name="AnySaved">Something is saved, maybe not everything</param>
internal record SaveResult(string? Error, bool AnySaved);

internal static class DraftSaver
{
    /// <summary>
    /// Saves changed rows, then changed included models, then new rows. Saved drafts have no changes anymore,
    /// so after an error the same drafts can be saved again
    /// </summary>
    public static async Task<SaveResult> SaveAsync<TItem, TId>(IDvlService<TItem, TId> service,
        IServiceProvider services, IReadOnlyList<EntityDraft> drafts)
        where TItem : DvlSqlEntityBase<TId>
    {
        // Validate all of them, to show every error at once
        var invalid = drafts.Where(d => !d.Validate()).ToList();
        if (invalid.Count > 0)
            return new SaveResult($"Not saved. {string.Join("; ", invalid.SelectMany(d => d.GetErrors()).Distinct())}", false);

        bool anySaved = false;
        try
        {
            // ToEntity fails when a not editable column was changed, so make all the objects before sending any
            var all = drafts.Select(d => (Draft: d, Entity: (TItem)d.ToEntity())).ToList();
            var changed = all.Where(d => d.Draft is { IsNew: false, HasOwnChanges: true }).ToList();
            var added = all.Where(d => d.Draft.IsNew).ToList();
            var included = Merge(drafts.Where(d => !d.IsNew).SelectMany(d => d.GetIncludedChanges()))
                .GroupBy(e => e.GetType())
                .Select(g => (Entities: g.ToList(), Client: EntityClients.Find(services, g.Key)
                                                            ?? throw new InvalidOperationException(
                                                                $"There is no service to save {g.Key.Name}")))
                .ToList();

            if (changed.Count > 0)
            {
                await (changed.Count == 1
                    ? service.UpdateAsync(new DvlCommand<TItem> { Entity = changed[0].Entity })
                    : service.UpdateRangeAsync(new DvlRangeCommand<TItem> { Entities = [..changed.Select(c => c.Entity)] }));
                anySaved = true;
                changed.ForEach(c => c.Draft.AcceptOwnChanges());
            }

            foreach (var (entities, client) in included)
            {
                await client.UpdateAsync(entities);
                anySaved = true;
            }

            foreach (var draft in drafts)
                draft.AcceptIncludedChanges();

            if (added.Count > 0)
            {
                await (added.Count == 1
                    ? service.AddAsync(new DvlCommand<TItem> { Entity = added[0].Entity })
                    : service.AddRangeAsync(new DvlRangeCommand<TItem> { Entities = [..added.Select(a => a.Entity)] }));
                anySaved = true;
                added.ForEach(a => a.Draft.AcceptOwnChanges());
            }

            return new SaveResult(null, anySaved);
        }
        catch (Exception ex)
        {
            return new SaveResult(
                $"{(anySaved ? "Only a part is saved, what is still marked is not" : "Not saved")}: {ErrorText.Get(ex)}", anySaved);
        }
    }

    // Two rows can have the same country, and different columns of it can be changed in each of them
    private static List<DvlSqlEntityBase> Merge(IEnumerable<IncludedChange> changes)
    {
        List<DvlSqlEntityBase> result = [];
        foreach (var same in changes.GroupBy(c => (c.Entity.GetType(), EntityTypes.GetId(c.Entity))))
        {
            var entity = same.First().Entity;
            var changed = same.First().Changed.ToHashSet();
            foreach (var change in same.Skip(1))
            foreach (var property in change.Changed)
            {
                object? value = property.GetValue(change.Entity);
                if (!changed.Add(property) && !Equals(property.GetValue(entity), value))
                    throw new InvalidOperationException(
                        $"{property.Name} of {EntityTypes.GetText(entity)} has different values in several rows");

                property.SetValue(entity, value);
            }

            result.Add(entity);
        }

        return result;
    }
}
