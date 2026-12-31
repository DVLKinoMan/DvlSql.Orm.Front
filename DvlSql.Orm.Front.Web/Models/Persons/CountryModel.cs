namespace DvlSql.Orm.Front.Web.Models.Persons;

public class CountryModel : DvlSqlEntityBase<int>
{
    [Select(true, 0, displayName: "Country Name")]
    public string Name { get; set; }
    [Select(true, 0, displayName: "Country Density")]
    public int Density { get; set; }
    public int? AddressId { get; set; }
    [Include]
    public AddressModel? Address { get; set; }
}