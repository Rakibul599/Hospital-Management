using HospitalManagement.Models.Entities;
using NHibernate.Mapping.ByCode;
using NHibernate.Mapping.ByCode.Conformist;

namespace HospitalManagement.Mappings
{
    /// <summary>
    /// NHibernate MappingByCode configuration for dbo.PatientRegistry.
    /// Read-only JOIN/aggregate properties (PatientName, PatientAge, TestsTotal,
    /// DoctorName, DoctorSpecialization) are intentionally unmapped.
    /// </summary>
    public class PatientRegistryMap : ClassMapping<PatientRegistry>
    {
        public PatientRegistryMap()
        {
            Schema("dbo");
            Table("PatientRegistry");

            Id(x => x.Id, m => m.Generator(Generators.Identity));

            Property(x => x.SerialId, m => m.NotNullable(true));
            Property(x => x.PatientId, m => m.NotNullable(true));
            Property(x => x.DoctorId, m => m.NotNullable(true));
            Property(x => x.AdmitDate, m => m.NotNullable(true));
            Property(x => x.Diagnosis, m => { m.Length(200); m.NotNullable(true); });
            Property(x => x.CabinNo, m => { m.Length(50); m.NotNullable(true); });
            Property(x => x.CabinFeePerDay, m => { m.Precision(10); m.Scale(2); m.NotNullable(true); });
            Property(x => x.DoctorFee, m => { m.Precision(10); m.Scale(2); m.NotNullable(true); });
            Property(x => x.OtherCharges, m => { m.Precision(10); m.Scale(2); m.NotNullable(true); });
            Property(x => x.ReleaseDate, m => m.NotNullable(false));
            Property(x => x.DateOfDeath, m => m.NotNullable(false));
            Property(x => x.ReasonOfDeath, m => { m.Length(200); m.NotNullable(false); });
            Property(x => x.Status, m => m.NotNullable(true));
            Property(x => x.CreationTime, m => m.NotNullable(true));
            Property(x => x.ModificationTime, m => m.NotNullable(true));
        }
    }
}
