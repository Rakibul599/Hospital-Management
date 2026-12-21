using NHibernate;
using NHibernate.Cfg;
using NHibernate.Dialect;
using NHibernate.Driver;

namespace HospitalManagement.Data
{
    /// <summary>
    /// Builds the NHibernate session factory (once, at startup).
    /// No entity mappings: repositories run their own SQL with
    /// session.CreateSQLQuery(...) (an IQuery) and turn rows into objects with
    /// SetResultTransformer(Transformers.AliasToBean&lt;T&gt;()), so each column
    /// alias must match a property name of T.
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

            return cfg.BuildSessionFactory();
        }
    }
}
