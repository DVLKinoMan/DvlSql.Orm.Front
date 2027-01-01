namespace DvlSql.Orm.Front.Web.Models.Persons;

public class CountryModel : DvlSqlEntityBase<int>
{
    [Select(true, 0, displayName: "Country Name")]
    [Filter(DvlFilterType.PatternString, displayName: "Country Name")]
    public string Name { get; set; }
    [Select(true, 0, displayName: "Country Density")]
    [Filter(DvlFilterType.Range, displayName: "Country Density")]
    public int Density { get; set; }
    [ForeignKey(typeof(AddressModel))]
    [Viewable(false, DisplayName = "Country Address")]
    public int? AddressId { get; set; }
    [Include]
    public AddressModel? Address { get; set; } = new();

    // The API refuses to save without these two, although it doesn't save them together with the country
    public object[] Cities => [];
}