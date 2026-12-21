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
        Task<PagedResult<PatientDto>> GetPagedAsync(int page, int pageSize, string? search);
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
        // Patient List search: code (P0001), name, phone, address or emergency contact.
        // :Search is "%text%" (LIKE wildcards escaped) or NULL for no search.
        private const string SearchWhere = @"
            WHERE  :Search IS NULL
               OR  'P' + FORMAT(Id, '0000') LIKE :Search
               OR  FullName LIKE :Search
               OR  Phone LIKE :Search
               OR  Address LIKE :Search
               OR  EmergencyContract LIKE :Search";

        private readonly ISession _session;

        public PatientRepository(ISession session)
        {
            _session = session;
        }

        /// <summary>
        /// Patient Registry dropdown: only the 3 columns it shows (code is built from Id).
        /// Patients already released (or released as deceased) are left out.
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
                SELECT p.Id, p.FullName, p.Age
                FROM   dbo.Patient p
                LEFT JOIN dbo.PatientRegistry r
                        ON r.PatientId = p.Id
                        AND r.Status IN (:Released,:Deceased)
                WHERE r.PatientId IS NULL
                ORDER BY p.Id;";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("Released", (int)RegistryStatus.Released, NHibernateUtil.Int32)
                .SetParameter("Deceased", (int)RegistryStatus.Deceased, NHibernateUtil.Int32)
                .SetResultTransformer(Transformers.AliasToBean<PatientDropdownDto>());

            var rows = await query.ListAsync<PatientDropdownDto>();
            foreach (var p in rows)
                p.PatientCode = $"P{p.Id:D4}";

            return rows;
        }

        /// <summary>
        /// One page of the Patient List (OFFSET/FETCH). A page past the end is
        /// moved back to the last page, so "load last page" works too.
        /// Query 1: counts. Query 2: the rows of the page.
        /// </summary>
        public async Task<PagedResult<PatientDto>> GetPagedAsync(int page, int pageSize, string? search)
        {
            // "%text%" with LIKE wildcards in the text escaped ([, %, _ are literal)
            var like = string.IsNullOrEmpty(search)
                ? null
                : "%" + search.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%";

            // 1) Matching rows + all rows
            IQuery countQuery = _session.CreateSQLQuery(@"
                    SELECT COUNT(*) AS TotalCount,
                           (SELECT COUNT(*) FROM dbo.Patient) AS AllCount
                    FROM   dbo.Patient" + SearchWhere + ";")
                .SetParameter("Search", like, NHibernateUtil.String)
                .SetResultTransformer(Transformers.AliasToBean<CountRow>());

            var counts = await countQuery.UniqueResultAsync<CountRow>();

            var lastPage = counts.TotalCount == 0 ? 1 : (counts.TotalCount + pageSize - 1) / pageSize;
            if (page > lastPage) page = lastPage;

            // 2) The rows of that page
            IQuery pageQuery = _session.CreateSQLQuery(@"
                    SELECT Id, FullName, Age, Gender, BloodGroup, Phone, Address, EmergencyContract
                    FROM   dbo.Patient" + SearchWhere + @"
                    ORDER BY Id
                    OFFSET :Skip ROWS
                    FETCH NEXT :Take ROWS ONLY;")
                .SetParameter("Search", like, NHibernateUtil.String)
                .SetParameter("Skip", (page - 1) * pageSize, NHibernateUtil.Int32)
                .SetParameter("Take", pageSize, NHibernateUtil.Int32)
                .SetResultTransformer(Transformers.AliasToBean<Patient>());

            var rows = await pageQuery.ListAsync<Patient>();

            return new PagedResult<PatientDto>
            {
                Items = rows.Select(ToDto).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalCount = counts.TotalCount,
                AllCount = counts.AllCount
            };
        }

        public async Task<bool> ExistsAsync(long id)
        {
            const string sql = @"
                SELECT CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.Patient WHERE Id = :Id
                ) THEN 1 ELSE 0 END AS Found;";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("Id", id, NHibernateUtil.Int64)
                .SetResultTransformer(Transformers.AliasToBean<ExistsRow>());

            var row = await query.UniqueResultAsync<ExistsRow>();
            return row.Found == 1;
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
        private static PatientDto ToDto(Patient p) => new()
        {
            Id = p.Id,
            PatientCode = $"P{p.Id:D4}",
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

        // Counts for the pager (aliases = property names)
        private sealed class CountRow
        {
            public int TotalCount { get; set; }
            public int AllCount { get; set; }
        }

        // EXISTS check: 1 = found, 0 = not found
        private sealed class ExistsRow
        {
            public int Found { get; set; }
        }
    }
}
