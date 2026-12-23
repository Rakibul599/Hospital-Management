using HospitalManagement.Models.Entities;
using NHibernate.Mapping.ByCode;
using NHibernate.Mapping.ByCode.Conformist;

namespace HospitalManagement.Mappings
{
    /// <summary>
    /// NHibernate MappingByCode configuration for dbo.MedicalTests.
    /// Read-only JOIN properties (PatientName, TestName) are intentionally unmapped.
    /// </summary>
    public class MedicalTestMap : ClassMapping<MedicalTest>
    {
        public MedicalTestMap()
        {
            Schema("dbo");
            Table("MedicalTests");

            Id(x => x.Id, m => m.Generator(Generators.Identity));

            Property(x => x.SerialId, m => m.NotNullable(true));
            Property(x => x.RegistryId, m => m.NotNullable(true));
            Property(x => x.TestId, m => m.NotNullable(true));
            Property(x => x.TestDate, m => m.NotNullable(true));
            Property(x => x.TestAmount, m => { m.Precision(10); m.Scale(2); m.NotNullable(true); });
            Property(x => x.ResultRemarks, m => { m.Length(250); m.NotNullable(false); });
            Property(x => x.CreationTime, m => m.NotNullable(true));
            Property(x => x.ModificationTime, m => m.NotNullable(false));
        }
    }
}
