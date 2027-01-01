namespace DvlSql.Orm.Front.Web.Models.Persons;

[Viewable(Dialog = true, Page = true)]
[Editable(Inline = true, Dialog = true, Page = true)]
[Addable(Inline = true, Dialog = true, Page = true)]
public class PersonModel : DvlSqlEntityBase<int>
{
    [Select]
    [Filter(DvlFilterType.PatternString)]
    [Viewable(CellTrigger = DvlCellTrigger.Link)]
    public string Name { get; set; }
    [Select]
    [Filter(DvlFilterType.Range)]
    public int Age { get; set; }
    [Viewable(DisplayName = "Country Id")]
    public int? CountryId { get; set; }
    [Viewable(DisplayName = "Address Id")]
    public int? AddressId { get; set; }

    // Update writes all columns, so the ones not shown must be here too, otherwise they would become null
    [Viewable(false), Editable(false), Addable(false)]
    public Guid? PersonDetailId { get; set; }

    // The API refuses to save without these. They are not columns, so they have no setters and are only sent
    public string IgnoredName => string.Empty;
    public object[] PhoneNumbers => [];

    [Include(WithFilters = true, WithInsideIncludes = true)]
    public CountryModel? Country { get; set; }
}