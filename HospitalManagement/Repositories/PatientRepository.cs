using HospitalManagement.Models.DTOs;
using HospitalManagement.Models.Entities;
using HospitalManagement.Models.Enums;
using NHibernate;
using NHibernate.Transform;
using ISession = NHibernate.ISession;

namespace HospitalManagement.Repositories
{
    public interface IPatientRepository
    {
        Task<IEnumerable<PatientDropdownDto>> GetDropdownAsync();
        Task<PagedResult<PatientDto>> GetPagedAsync(PageRequest request);
        /// <summary>True if a patient with this id exists (validation only; no row is read).</summary>
        Task<bool> ExistsAsync(long id);
        Task InsertAsync(Patient patient);
    }

    /// <summary>
    /// Patient data access: raw SQL through NHibernate IQuery; rows become objects
    /// with SetResultTransformer(AliasToBean), so column aliases match property names.
    /// </summary>
    public class PatientRepository : IPatientRepository
    {
        // Sortable list columns (DataTables column name → SQL): SL and Age only.
        private static readonly Dictionary<string, string> SortColumns = new()
        {
            ["patientCode"] = "SerialId",
            ["age"] = "Age"
        };

        private readonly ISession _session;

        public PatientRepository(ISession session)
        {
            _session = session;
        }

        /// <summary>
        /// Patient Registry dropdown: only the 3 columns it shows (code is built from Id).
        /// One patient can have many registries (re-admission after release), so only
        /// patients admitted right now or deceased are left out.
        /// </summary>
        public async Task<IEnumerable<PatientDropdownDto>> GetDropdownAsync()
        {
            //const string sql = @"
            //    SELECT p.Id, p.FullName, p.Age
            //    FROM   dbo.Patient p
            //    WHERE  NOT EXISTS (
            //               SELECT 1 FROM dbo.PatientRegistry r
            //               WHERE  r.PatientId = p.Id
            //                 AND  r.Status IN (:Released, :Deceased))
            //    ORDER BY p.Id;";
            const string sql = @"
                SELECT p.Id, p.SerialId, CONCAT('P', p.SerialId) AS PatientCode, p.FullName, p.Age
                FROM   dbo.Patient p
                LEFT JOIN dbo.PatientRegistry r
                        ON r.PatientId = p.Id
                        AND r.Status IN (:Admitted,:Deceased)
                WHERE r.PatientId IS NULL
                ORDER BY p.Id;";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("Admitted", (int)RegistryStatus.Admitted, NHibernateUtil.Int32)
                .SetParameter("Deceased", (int)RegistryStatus.Deceased, NHibernateUtil.Int32)
                .SetResultTransformer(Transformers.AliasToBean<PatientDropdownDto>());

            return await query.ListAsync<PatientDropdownDto>();
        }

        /// <summary>
        /// One page of the Patient List (OFFSET/FETCH) in a single query execution.
        /// </summary>
        public async Task<PagedResult<PatientDto>> GetPagedAsync(PageRequest request)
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
                whereSql = "WHERE ('P' + CAST(SerialId AS VARCHAR(20)) LIKE :Search OR FullName LIKE :Search OR Phone LIKE :Search OR Address LIKE :Search OR EmergencyContract LIKE :Search)";
                countCols = "COUNT(*) OVER() AS TotalCount, (SELECT COUNT(*) FROM dbo.Patient) AS AllCount";
            }

            var sql = $@"
                SELECT Id, SerialId, CONCAT('P', SerialId) AS PatientCode, FullName, Age, Gender, BloodGroup, Phone, Address, EmergencyContract, {countCols}
                FROM   dbo.Patient {whereSql}
                {SqlPaging.OrderBy(request, SortColumns, "Id")}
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

            return new PagedResult<PatientDto>
            {
                Items = rows.Select(ToDto).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalCount = total,
                AllCount = allCount
            };
        }

        /// <summary>One page of the list query (OFFSET :Skip / FETCH :Take), with the search when given.</summary>
        private async Task<IList<PatientPagedRow>> ListPageRowsAsync(string sql, string? like, long skip, int take)
        {
            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("Skip", skip, NHibernateUtil.Int64)
                .SetParameter("Take", take, NHibernateUtil.Int32)
                .SetResultTransformer(Transformers.AliasToBean<PatientPagedRow>());

            if (string.IsNullOrEmpty(like) == false)
                query.SetParameter("Search", like, NHibernateUtil.String);

            return await query.ListAsync<PatientPagedRow>();
        }

        public async Task<bool> ExistsAsync(long id)
        {
            const string sql = @"
                SELECT TOP 1 1 AS Found
                FROM   dbo.Patient WHERE Id = :Id;";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("Id", id, NHibernateUtil.Int64)
                .SetResultTransformer(Transformers.AliasToBean<ExistsRow>());

            var row = await query.UniqueResultAsync<ExistsRow?>();
            return row is not null;   // a row = found
        }

        public async Task InsertAsync(Patient patient)
        {
            const string sql = @"
                INSERT INTO dbo.Patient
                    (FullName, Age, Gender, BloodGroup, Phone, Address, EmergencyContract, CreationTime, ModificationTime)
                VALUES
                    (:FullName, :Age, :Gender, :BloodGroup, :Phone, :Address, :EmergencyContract, GETDATE(), GETDATE());";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("FullName", patient.FullName, NHibernateUtil.String)
                .SetParameter("Age", patient.Age, NHibernateUtil.Int32)
                .SetParameter("Gender", patient.Gender, NHibernateUtil.Int32)
                .SetParameter("BloodGroup", patient.BloodGroup, NHibernateUtil.Int32)
                .SetParameter("Phone", patient.Phone, NHibernateUtil.AnsiString)
                .SetParameter("Address", patient.Address, NHibernateUtil.AnsiString)
                .SetParameter("EmergencyContract", patient.EmergencyContract, NHibernateUtil.AnsiString);

            await query.ExecuteUpdateAsync();
        }

        // Patient row → PatientDto (display values: P0001, "Male", "B+")
        private static PatientDto ToDto(PatientPagedRow p) => new()
        {
            Id = p.Id,
            PatientCode = p.PatientCode,
            FullName = p.FullName ?? string.Empty,
            Age = p.Age,
            Gender = Enum.IsDefined(typeof(Gender), p.Gender) ? ((Gender)p.Gender).ToString() : string.Empty,
            BloodGroup = p.BloodGroup is int bg && Enum.IsDefined(typeof(BloodGroup), bg)
                ? ((BloodGroup)bg).ToDisplay()
                : null,
            Phone = p.Phone,
            Address = p.Address,
            EmergencyContract = p.EmergencyContract
        };

        // TOP 1 check: a row means found, no row (null) means not found
        private sealed class ExistsRow
        {
            public int Found { get; set; }
        }

        private sealed class PatientPagedRow : Patient
        {
            public string PatientCode { get; set; } = string.Empty;
            public int TotalCount { get; set; }
            public int AllCount { get; set; }
        }
    }
}
