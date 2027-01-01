namespace DvlSql.Orm.Front.Web.Models.Persons;

public class PersonDetailModel : DvlSqlEntityBase<Guid>
{
    public string MiddleName { get; set; } = string.Empty;
    public int Level { get; set; }
    public string Biography { get; set; } = string.Empty;

    // Shown in dropdowns, the Id is too long there
    public override string ToString() => $"{MiddleName} (level {Level})";
}
