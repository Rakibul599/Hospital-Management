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
        // Sortable list columns (DataTables column name → SQL)
        private static readonly Dictionary<string, string> SortColumns = new()
        {
            ["testCode"] = "m.SerialId",
            ["registryCode"] = "r.SerialId"
        };

        private readonly ISession _session;

        public MedicalTestRepository(ISession session)
        {
            _session = session;
        }

        /// <summary>
        /// One page of the Medical Test Records list in a single query execution.
        /// </summary>
        public async Task<PagedResult<MedicalTestDto>> GetPagedAsync(PageRequest request)
        {
            var page = request.Page;
            if (page < 1) page = 1;

            var pageSize = request.PageSize;
            if (pageSize < 1) pageSize = PageRequest.DefaultPageSize;
            if (pageSize > 100) pageSize = 100;

            var search = request.Search?.Trim();
            if (string.IsNullOrEmpty(search) == false && search.Length > PageRequest.MaxSearchLength)
                search = search[..PageRequest.MaxSearchLength];
            var like = SqlPaging.LikePattern(search);

            var whereSql = string.Empty;
            var countCols = "COUNT(*) OVER() AS TotalCount, 0 AS AllCount";
            if (string.IsNullOrEmpty(like) == false)
            {
                whereSql = "WHERE ('T' + CAST(m.SerialId AS VARCHAR(20)) LIKE :Search OR 'H' + CAST(r.SerialId AS VARCHAR(20)) LIKE :Search OR p.FullName LIKE :Search OR c.TestName LIKE :Search OR m.ResultRemarks LIKE :Search)";
                countCols = "COUNT(*) OVER() AS TotalCount, (SELECT COUNT(*) FROM dbo.MedicalTests) AS AllCount";
            }

            var sql = $@"
                SELECT  m.Id, m.SerialId, m.RegistryId, m.TestId, m.TestDate, m.TestAmount, m.ResultRemarks,
                        CONCAT('T', m.SerialId) AS TestCode,
                        CONCAT('H', r.SerialId) AS RegistryCode,
                        p.FullName AS PatientName,
                        c.TestName AS TestName,
                        {countCols}
                FROM    dbo.MedicalTests m
                        INNER JOIN dbo.PatientRegistry r ON r.Id = m.RegistryId
                        INNER JOIN dbo.Patient         p ON p.Id = r.PatientId
                        INNER JOIN dbo.TestCatalog     c ON c.Id = m.TestId
                {whereSql}
                {SqlPaging.OrderBy(request, SortColumns, "m.Id")}
                OFFSET :Skip ROWS FETCH NEXT :Take ROWS ONLY;";


            var rows = await ListPageRowsAsync(sql, like, SqlPaging.Skip(page, pageSize), pageSize);

            // A page past the end (e.g. "go to last page") becomes the last page
            if (rows.Count == 0 && page > 1)
            {
                var first = await ListPageRowsAsync(sql, like, 0, 1);
                var matching = 0;
                if (first.Count > 0)
                    matching = first[0].TotalCount;

                page = SqlPaging.ClampPage(page, pageSize, matching);
                if (matching > 0)
                    rows = await ListPageRowsAsync(sql, like, SqlPaging.Skip(page, pageSize), pageSize);
            }

            var total = 0;
            var allCount = 0;
            if (rows.Count > 0)
            {
                total = rows[0].TotalCount;
                allCount = total;
                if (string.IsNullOrEmpty(like) == false)
                    allCount = rows[0].AllCount;
            }

            return new PagedResult<MedicalTestDto>
            {
                Items = rows.Select(ToDto).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalCount = total,
                AllCount = allCount
            };
        }

        /// <summary>One page of the list query (OFFSET :Skip / FETCH :Take), with the search when given.</summary>
        private async Task<IList<MedicalTestPagedRow>> ListPageRowsAsync(string sql, string? like, long skip, int take)
        {
            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("Skip", skip, NHibernateUtil.Int64)
                .SetParameter("Take", take, NHibernateUtil.Int32)
                .SetResultTransformer(Transformers.AliasToBean<MedicalTestPagedRow>());

            if (string.IsNullOrEmpty(like) == false)
                query.SetParameter("Search", like, NHibernateUtil.String);

            return await query.ListAsync<MedicalTestPagedRow>();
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
            TestCode = m.TestCode ?? $"T{m.SerialId}",
            RegistryId = m.RegistryId,
            RegistryCode = m.RegistryCode ?? string.Empty,
            PatientName = m.PatientName ?? string.Empty,
            TestId = m.TestId,
            TestName = m.TestName ?? string.Empty,
            TestDate = DateDisplay.Format(m.TestDate.Date),
            TestAmount = m.TestAmount,
            ResultRemarks = m.ResultRemarks
        };

        private sealed class MedicalTestPagedRow : MedicalTest
        {
            public int TotalCount { get; set; }
            public int AllCount { get; set; }
        }
    }
}
