using HospitalManagement.Models.DTOs;
using HospitalManagement.Models.Entities;
using NHibernate;
using NHibernate.Transform;
using ISession = NHibernate.ISession;

namespace HospitalManagement.Repositories
{
    public interface ITestCatalogRepository
    {
        /// <summary>
        /// Tests with the given status, grouped by category (otherGroup when empty).
        /// A group is placed by its smallest SortOrder, otherGroup last,
        /// tests by SortOrder, TestName inside a group.
        /// </summary>
        Task<IEnumerable<TestCategoryGroupDto>> GetByStatusGroupedAsync(int status, string otherGroup);
        /// <summary>Full catalog row: only where its data is needed (the test price).</summary>
        Task<TestCatalog?> GetByIdAsync(int id);
        /// <summary>True if a test with this id exists (validation only).</summary>
        Task<bool> ExistsAsync(int id);
        /// <summary>True if the test exists and has this status (validation only).</summary>
        Task<bool> HasStatusAsync(int id, int status);
    }

    /// <summary>
    /// TestCatalog data access: raw SQL through NHibernate IQuery; rows become objects
    /// with SetResultTransformer(AliasToBean), so column aliases match property names.
    /// </summary>
    public class TestCatalogRepository : ITestCatalogRepository
    {
        private const string SelectColumns =
            "Id, TestName, TestAmount, Category, SortOrder, Status, CreationTime, ModificationTime";

        private readonly ISession _session;

        public TestCatalogRepository(ISession session)
        {
            _session = session;
        }

        public async Task<IEnumerable<TestCategoryGroupDto>> GetByStatusGroupedAsync(int status, string otherGroup)
        {
            // Only the columns the dropdown needs. SQL decides the order; LINQ only groups.
            const string sql = @"
                WITH T AS (
                    SELECT  Id, TestName, TestAmount, SortOrder,
                            ISNULL(NULLIF(LTRIM(RTRIM(Category)), N''), :OtherGroup) AS GroupKey
                    FROM    dbo.TestCatalog
                    WHERE   Status = :Status
                )
                SELECT  Id, TestName, TestAmount,
                        FIRST_VALUE(GroupKey) OVER (PARTITION BY GroupKey ORDER BY SortOrder, TestName) AS GroupName
                FROM    T
                ORDER BY CASE WHEN GroupKey = :OtherGroup THEN 1 ELSE 0 END,
                         MIN(SortOrder) OVER (PARTITION BY GroupKey),
                         GroupKey,
                         SortOrder,
                         TestName;";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("Status", status, NHibernateUtil.Int32)
                .SetParameter("OtherGroup", otherGroup, NHibernateUtil.String)
                .SetResultTransformer(Transformers.AliasToBean<TestGroupRow>());

            var rows = await query.ListAsync<TestGroupRow>();

            // GroupBy keeps the SQL order: groups in order of their first row, tests in row order.
            return rows.GroupBy(r => r.GroupName, StringComparer.OrdinalIgnoreCase)
                       .Select(g => new TestCategoryGroupDto
                       {
                           Category = g.Key,
                           Tests = g.Select(r => new TestCatalogDto
                           {
                               Id = r.Id,
                               TestName = r.TestName,
                               TestAmount = r.TestAmount
                           }).ToList()
                       })
                       .ToList();
        }

        public async Task<TestCatalog?> GetByIdAsync(int id)
        {
            var sql = $"SELECT {SelectColumns} FROM dbo.TestCatalog WHERE Id = :Id;";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("Id", id, NHibernateUtil.Int32)
                .SetResultTransformer(Transformers.AliasToBean<TestCatalog>());

            return await query.UniqueResultAsync<TestCatalog?>();
        }

        public async Task<bool> ExistsAsync(int id)
        {
            const string sql = @"
                SELECT CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.TestCatalog WHERE Id = :Id
                ) THEN 1 ELSE 0 END AS Found;";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("Id", id, NHibernateUtil.Int32)
                .SetResultTransformer(Transformers.AliasToBean<ExistsRow>());

            var row = await query.UniqueResultAsync<ExistsRow>();
            return row.Found == 1;
        }

        public async Task<bool> HasStatusAsync(int id, int status)
        {
            const string sql = @"
                SELECT CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.TestCatalog WHERE Id = :Id AND Status = :Status
                ) THEN 1 ELSE 0 END AS Found;";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("Id", id, NHibernateUtil.Int32)
                .SetParameter("Status", status, NHibernateUtil.Int32)
                .SetResultTransformer(Transformers.AliasToBean<ExistsRow>());

            var row = await query.UniqueResultAsync<ExistsRow>();
            return row.Found == 1;
        }

        // One row of the grouped dropdown query (aliases = property names)
        private sealed class TestGroupRow
        {
            public int Id { get; set; }
            public string TestName { get; set; } = string.Empty;
            public decimal TestAmount { get; set; }
            public string GroupName { get; set; } = string.Empty;
        }

        // EXISTS check: 1 = found, 0 = not found
        private sealed class ExistsRow
        {
            public int Found { get; set; }
        }
    }
}
