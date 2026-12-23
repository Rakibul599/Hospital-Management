using HospitalManagement.Models.Entities;
using NHibernate.Mapping.ByCode;
using NHibernate.Mapping.ByCode.Conformist;

namespace HospitalManagement.Mappings
{
    /// <summary>
    /// NHibernate MappingByCode configuration for dbo.TestCatalog.
    /// </summary>
    public class TestCatalogMap : ClassMapping<TestCatalog>
    {
        public TestCatalogMap()
        {
            Schema("dbo");
            Table("TestCatalog");

            Id(x => x.Id, m => m.Generator(Generators.Identity));

            Property(x => x.TestName, m => { m.Length(100); m.NotNullable(true); });
            Property(x => x.TestAmount, m => { m.Precision(10); m.Scale(2); m.NotNullable(true); });
            Property(x => x.Category, m => { m.Length(50); m.NotNullable(false); });
            Property(x => x.SortOrder, m => m.NotNullable(true));
            Property(x => x.Status, m => m.NotNullable(true));
            Property(x => x.CreationTime, m => m.NotNullable(true));
            Property(x => x.ModificationTime, m => m.NotNullable(true));
        }
    }
}
