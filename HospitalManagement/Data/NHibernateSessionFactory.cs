using NHibernate;
using NHibernate.Cfg;
using NHibernate.Dialect;
using NHibernate.Driver;
using NHibernate.Mapping.ByCode;

namespace HospitalManagement.Data
{
    /// <summary>
    /// Builds the NHibernate session factory (once, at startup).
    /// Entity mappings are registered via MappingByCode (Mappings/*Map.cs),
    /// while repositories continue to run raw SQL with session.CreateSQLQuery(...)
    /// and SetResultTransformer(Transformers.AliasToBean&lt;T&gt;()).
    /// </summary>
    public static class NHibernateSessionFactory
    {
        public static ISessionFactory Build(IConfiguration configuration)
        {
            var connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

            var cfg = new Configuration();
            cfg.DataBaseIntegration(db =>
            {
                db.ConnectionString = connectionString;
                db.Dialect<MsSql2012Dialect>();
                db.Driver<MicrosoftDataSqlClientDriver>();
            });

            var mapper = new ModelMapper();
            mapper.AddMappings(typeof(NHibernateSessionFactory).Assembly.GetExportedTypes());
            cfg.AddMapping(mapper.CompileMappingForAllExplicitlyAddedEntities());

            return cfg.BuildSessionFactory();
        }
    }
}
