using Radzen;

namespace DvlSql.Orm.Front.Components;

internal static class DialogExtensions
{
    /// <param name="text">The row to delete, so a wrong one is noticed</param>
    public static async Task<bool> ConfirmDeleteAsync(this DialogService dialogService, string title, string text) =>
        await dialogService.OpenAsync<ComponentDeleteConfirmation>(title,
            new Dictionary<string, object> { [nameof(ComponentDeleteConfirmation.Text)] = text },
            new DialogOptions { Width = "min(28rem, 94vw)" }) is true;

    public static async Task<bool> ConfirmDiscardAsync(this DialogService dialogService) =>
        await dialogService.Confirm("Your changes are not saved yet.", "Discard changes?",
            new ConfirmOptions { OkButtonText = "Discard", CancelButtonText = "Keep editing" }) == true;
}
