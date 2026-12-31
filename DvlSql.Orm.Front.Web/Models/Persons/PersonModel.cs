namespace DvlSql.Orm.Front.Web.Models.Persons;

public class PersonModel : DvlSqlEntityBase<int>
{
    [Select]
    [Filter(DvlFilterType.PatternString)]
    public string Name { get; set; }
    [Select]
    [Filter(DvlFilterType.Range)]
    public int Age { get; set; }
    public int? CountryId { get; set; }
    public int? AddressId { get; set; }
    [Include(WithFilters = true, WithInsideIncludes = true)]
    public CountryModel? Country { get; set; }
}