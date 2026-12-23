using HospitalManagement.Models.Entities;
using NHibernate.Mapping.ByCode;
using NHibernate.Mapping.ByCode.Conformist;

namespace HospitalManagement.Mappings
{
    /// <summary>
    /// NHibernate MappingByCode configuration for dbo.Transactions.
    /// </summary>
    public class TransactionMap : ClassMapping<Transaction>
    {
        public TransactionMap()
        {
            Schema("dbo");
            Table("Transactions");

            Id(x => x.Id, m => m.Generator(Generators.Identity));

            Property(x => x.RegistryId, m => m.NotNullable(true));
            Property(x => x.Amount, m => { m.Precision(10); m.Scale(2); m.NotNullable(true); });
            Property(x => x.PaymentDate, m => m.NotNullable(true));
        }
    }
}
