using DvlSql.Orm.Front.Web.Models.Persons;

namespace DvlSql.Orm.Front.Web.Services;

// Not used directly: dropdowns find the service by the model
public interface ICountryService : IDvlService<CountryModel, int>;

public interface IAddressService : IDvlService<AddressModel, int>;

public interface IPersonDetailService : IDvlService<PersonDetailModel, Guid>;
