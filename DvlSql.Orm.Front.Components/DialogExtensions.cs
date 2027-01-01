using Radzen;

namespace DvlSql.Orm.Front.Components;

internal static class DialogExtensions
{
    public static async Task<bool> ConfirmDiscardAsync(this DialogService dialogService) =>
        await dialogService.Confirm("Your changes are not saved yet.", "Discard changes?",
            new ConfirmOptions { OkButtonText = "Discard", CancelButtonText = "Keep editing" }) == true;
}
