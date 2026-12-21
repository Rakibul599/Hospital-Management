using HospitalManagement.Models.DTOs;
using HospitalManagement.Models.Entities;
using HospitalManagement.Services;
using NHibernate;
using NHibernate.Transform;
using ISession = NHibernate.ISession;

namespace HospitalManagement.Repositories
{
    public interface IMedicalTestRepository
    {
        /// <summary>One page of the Medical Test Records list (search + sort done in SQL).</summary>
        Task<PagedResult<MedicalTestDto>> GetPagedAsync(PageRequest request);
        Task InsertAsync(MedicalTest test);
    }

    /// <summary>
    /// MedicalTests data access: raw SQL through NHibernate IQuery; rows become
    /// MedicalTest objects with SetResultTransformer(AliasToBean), then display DTOs.
    /// </summary>
    public class MedicalTestRepository : IMedicalTestRepository
    {
        // Only the columns the Medical Test Records table shows + patient and test names via JOIN
        private const string SelectWithJoins = @"
            SELECT  m.Id, m.RegistryId, m.TestId, m.TestDate, m.TestAmount, m.ResultRemarks,
                    p.FullName AS PatientName,
                    c.TestName AS TestName
            FROM    dbo.MedicalTests m
                    INNER JOIN dbo.PatientRegistry r ON r.Id = m.RegistryId
                    INNER JOIN dbo.Patient         p ON p.Id = r.PatientId
                    INNER JOIN dbo.TestCatalog     c ON c.Id = m.TestId";

        // Test records search: test code (T0001), registry code (H0001), patient name,
        // test name, result / remarks. :Search is "%text%" or NULL.
        private const string SearchWhere = @"
            WHERE   :Search IS NULL
               OR   'T' + FORMAT(m.Id, '0000') LIKE :Search
               OR   'H' + FORMAT(m.RegistryId, '0000') LIKE :Search
               OR   p.FullName LIKE :Search
               OR   c.TestName LIKE :Search
               OR   m.ResultRemarks LIKE :Search";

        // Sortable list columns (DataTables column name → SQL)
        private static readonly Dictionary<string, string> SortColumns = new()
        {
            ["testCode"] = "m.Id",
            ["registryCode"] = "m.RegistryId",
            ["patientName"] = "p.FullName",
            ["testName"] = "c.TestName",
            ["testDate"] = "m.TestDate",
            ["testAmount"] = "m.TestAmount",
            ["resultRemarks"] = "m.ResultRemarks"
        };

        private readonly ISession _session;

        public MedicalTestRepository(ISession session)
        {
            _session = session;
        }

        /// <summary>
        /// Query 1: counts (matching + all). Query 2: the rows of the page (OFFSET/FETCH).
        /// A page past the end is moved back to the last page.
        /// </summary>
        public async Task<PagedResult<MedicalTestDto>> GetPagedAsync(PageRequest request)
        {
            var like = SqlPaging.LikePattern(request.Search);

            IQuery countQuery = _session.CreateSQLQuery(@"
                    SELECT  COUNT(*) AS TotalCount,
                            (SELECT COUNT(*) FROM dbo.MedicalTests) AS AllCount
                    FROM    dbo.MedicalTests m
                            INNER JOIN dbo.PatientRegistry r ON r.Id = m.RegistryId
                            INNER JOIN dbo.Patient         p ON p.Id = r.PatientId
                            INNER JOIN dbo.TestCatalog     c ON c.Id = m.TestId" + SearchWhere + ";")
                .SetParameter("Search", like, NHibernateUtil.String)
                .SetResultTransformer(Transformers.AliasToBean<PageCountRow>());

            var counts = await countQuery.UniqueResultAsync<PageCountRow>();
            var page = SqlPaging.ClampPage(request.Page, request.PageSize, counts.TotalCount);

            IQuery pageQuery = _session.CreateSQLQuery(
                    SelectWithJoins + SearchWhere + @"
                    " + SqlPaging.OrderBy(request, SortColumns, "m.Id") + @"
                    OFFSET :Skip ROWS FETCH NEXT :Take ROWS ONLY;")
                .SetParameter("Search", like, NHibernateUtil.String)
                .SetParameter("Skip", (page - 1) * request.PageSize, NHibernateUtil.Int32)
                .SetParameter("Take", request.PageSize, NHibernateUtil.Int32)
                .SetResultTransformer(Transformers.AliasToBean<MedicalTest>());

            var rows = await pageQuery.ListAsync<MedicalTest>();

            return new PagedResult<MedicalTestDto>
            {
                Items = rows.Select(ToDto).ToList(),
                Page = page,
                PageSize = request.PageSize,
                TotalCount = counts.TotalCount,
                AllCount = counts.AllCount
            };
        }

        public async Task InsertAsync(MedicalTest test)
        {
            // The price is always taken from the catalog, inside the same statement
            // (test.TestAmount is not used)
            const string sql = @"
                INSERT INTO dbo.MedicalTests
                    (RegistryId, TestId, TestDate, TestAmount, ResultRemarks, CreationTime)
                SELECT  :RegistryId, c.Id, :TestDate, c.TestAmount, :ResultRemarks, GETDATE()
                FROM    dbo.TestCatalog c
                WHERE   c.Id = :TestId;";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("RegistryId", test.RegistryId, NHibernateUtil.Int64)
                .SetParameter("TestId", test.TestId, NHibernateUtil.Int32)
                .SetParameter("TestDate", test.TestDate.Date, NHibernateUtil.Date)
                .SetParameter("ResultRemarks", test.ResultRemarks, NHibernateUtil.String);

            // No row inserted only if the test was removed from the catalog after validation
            if (await query.ExecuteUpdateAsync() == 0)
                throw new InvalidOperationException($"Test {test.TestId} was not found in the catalog.");
        }

        // Row → MedicalTestDto (display values: T0001, H0001, "20 Dec 2026")
        private static MedicalTestDto ToDto(MedicalTest m) => new()
        {
            Id = m.Id,
            TestCode = $"T{m.Id:D4}",
            RegistryId = m.RegistryId,
            RegistryCode = $"H{m.RegistryId:D4}",
            PatientName = m.PatientName ?? string.Empty,
            TestId = m.TestId,
            TestName = m.TestName ?? string.Empty,
            TestDate = DateDisplay.Format(m.TestDate.Date),
            TestAmount = m.TestAmount,
            ResultRemarks = m.ResultRemarks
        };
    }
}
