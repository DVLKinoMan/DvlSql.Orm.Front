namespace DvlSql.Orm.Front.Web.Models.Persons;

public class AddressModel : DvlSqlEntityBase<int>
{
    [Select(true, 0, displayName: "Address Street")]
    public string? Street { get; set; }
    [Select(true, 0, displayName: "Address City")]
    public string? City { get; set; }
    [Select(true, 0, displayName: "Address State")]
    public string? State { get; set; }
    [Select(true, 0, displayName: "Address Zip")]
    public string? Zip { get; set; }
}