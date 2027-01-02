namespace DvlSql.Orm.Front.Web.Models.Persons;

[Authorized]
[Viewable(Dialog = true, Page = true)]
[Editable(Inline = true, Dialog = true, Page = true)]
[Addable(Inline = true, Dialog = true, Page = true)]
[Deletable]
public class PersonModel : DvlSqlEntityBase<int>
{
    [Image]
    [Select(DisplayName = "Photo")]
    public string? ImageUrl { get; set; }
    [Select]
    [Filter(DvlFilterType.PatternString)]
    [Viewable(CellTrigger = DvlCellTrigger.Link)]
    public string Name { get; set; }
    [Select]
    [Filter(DvlFilterType.Range)]
    public int Age { get; set; }
    [ForeignKey(typeof(CountryModel))]
    [Viewable(DisplayName = "Country")]
    public int? CountryId { get; set; }
    [ForeignKey(typeof(AddressModel))]
    [Viewable(DisplayName = "Address")]
    public int? AddressId { get; set; }

    [ForeignKey(typeof(PersonDetailModel))]
    [Viewable(DisplayName = "Details")]
    public Guid? PersonDetailId { get; set; }

    // The API refuses to save without these. They are not columns, so they have no setters and are only sent
    public string IgnoredName => string.Empty;
    public object[] PhoneNumbers => [];

    [Include(WithFilters = true, Editable = true, WithInsideIncludes = true)]
    public CountryModel? Country { get; set; }
}