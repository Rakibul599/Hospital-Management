using HospitalManagement.Models.Entities;
using NHibernate.Mapping.ByCode;
using NHibernate.Mapping.ByCode.Conformist;

namespace HospitalManagement.Mappings
{
    /// <summary>
    /// NHibernate MappingByCode configuration for dbo.Doctors.
    /// </summary>
    public class DoctorMap : ClassMapping<Doctor>
    {
        public DoctorMap()
        {
            Schema("dbo");
            Table("Doctors");

            Id(x => x.Id, m => m.Generator(Generators.Identity));

            Property(x => x.FullName, m => { m.Length(100); m.NotNullable(true); });
            Property(x => x.Specialization, m => { m.Length(100); m.NotNullable(false); });
            Property(x => x.Status, m => m.NotNullable(true));
            Property(x => x.CreationTime, m => m.NotNullable(true));
            Property(x => x.ModificationTime, m => m.NotNullable(false));
        }
    }
}
