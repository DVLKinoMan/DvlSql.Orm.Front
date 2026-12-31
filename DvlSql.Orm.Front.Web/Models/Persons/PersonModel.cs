namespace DvlSql.Orm.Front.Web.Models.Persons;

public class PersonModel : DvlSqlEntityBase<int>
{
    [Select]
    public string Name { get; set; }
    [Select]
    public int Age { get; set; }
    public int? CountryId { get; set; }
    public int? AddressId { get; set; }
    [Include]
    public CountryModel? Country { get; set; }
}