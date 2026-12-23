using HospitalManagement.Models.Entities;
using NHibernate.Mapping.ByCode;
using NHibernate.Mapping.ByCode.Conformist;

namespace HospitalManagement.Mappings
{
    /// <summary>
    /// NHibernate MappingByCode configuration for dbo.Patient.
    /// </summary>
    public class PatientMap : ClassMapping<Patient>
    {
        public PatientMap()
        {
            Schema("dbo");
            Table("Patient");

            Id(x => x.Id, m => m.Generator(Generators.Identity));

            Property(x => x.SerialId, m => m.NotNullable(true));
            Property(x => x.FullName, m => { m.Length(60); m.NotNullable(true); });
            Property(x => x.Age, m => m.NotNullable(true));
            Property(x => x.Gender, m => m.NotNullable(true));
            Property(x => x.BloodGroup, m => m.NotNullable(false));
            Property(x => x.Phone, m => { m.Length(20); m.NotNullable(false); });
            Property(x => x.Address, m => { m.Length(150); m.NotNullable(false); });
            Property(x => x.EmergencyContract, m => { m.Length(20); m.NotNullable(false); });
            Property(x => x.CreationTime, m => m.NotNullable(true));
            Property(x => x.ModificationTime, m => m.NotNullable(true));
        }
    }
}
