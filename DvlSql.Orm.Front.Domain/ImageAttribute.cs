namespace DvlSql.Orm.Front.Domain;

/// <summary>
/// The property is a picture. A string holds its address, or the picture itself as a data URL when it was chosen
/// from the computer. A byte array holds the content of the file.
/// The first one in the model is the picture of the whole row
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public class ImageAttribute : Attribute;
