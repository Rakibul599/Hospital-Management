using HospitalManagement.Models.DTOs;
using HospitalManagement.Models.Entities;
using HospitalManagement.Services;
using NHibernate;
using NHibernate.Transform;
using ISession = NHibernate.ISession;

namespace HospitalManagement.Repositories
{
    public interface IPatientRegistryRepository
    {
        /// <summary>One page of the Patient Registry list (search + sort done in SQL).</summary>
        Task<PagedResult<PatientRegistry>> GetPagedAsync(PageRequest request);
        Task<IEnumerable<RegistryDropdownDto>> GetDropdownByStatusAsync(int status);
        /// <summary>Only the values the release bill needs (fees, paid, tests total, admit date).</summary>
        Task<RegistryBillInfo?> GetBillInfoAsync(long id);
        /// <summary>True if the date (day only) is before the registry's admit date (validation only).</summary>
        Task<bool> IsBeforeAdmitDateAsync(long id, DateTime date);
        /// <summary>True if a registry with this id exists (validation only).</summary>
        Task<bool> ExistsAsync(long id);
        /// <summary>True if the registry exists and has this status (validation only).</summary>
        Task<bool> HasStatusAsync(long id, int status);
        Task InsertAsync(PatientRegistry registry);
        Task<bool> PatientHasStatusAsync(long patientId, int status);
        Task<bool> CabinHasStatusAsync(string cabinNo, int status);
        Task<bool> ReleaseAsync(long id, DateTime releaseDate, int newStatus, decimal payment,
            DateTime? dateOfDeath, string? reasonOfDeath, int expectedStatus);
    }

    /// <summary>
    /// PatientRegistry data access: raw SQL through NHibernate IQuery; rows become objects
    /// with SetResultTransformer(AliasToBean), so column aliases match property names.
    /// </summary>
    public class PatientRegistryRepository : IPatientRegistryRepository
    {
        // Registry columns + patient and doctor names via JOIN (aliases = PatientRegistry properties)
        private const string SelectWithJoins = @"
            SELECT  r.Id, r.PatientId, r.DoctorId, r.AdmitDate, r.Diagnosis, r.CabinNo,
                    r.CabinFeePerDay, r.DoctorFee, r.OtherCharges, r.PaidAmount,
                    r.ReleaseDate, r.Status, r.CreationTime, r.ModificationTime,
                    r.DateOfDeath, r.ReasonOfDeath,
                    p.FullName       AS PatientName,
                    p.Age            AS PatientAge,
                    d.FullName       AS DoctorName,
                    d.Specialization AS DoctorSpecialization,
                    ISNULL((SELECT SUM(mt.TestAmount) FROM dbo.MedicalTests mt WHERE mt.RegistryId = r.Id), 0) AS TestsTotal
            FROM    dbo.PatientRegistry r
                    INNER JOIN dbo.Patient p ON p.Id = r.PatientId
                    INNER JOIN dbo.Doctors d ON d.Id = r.DoctorId";

        // Registry list search: registry code (H0001), patient code (P0001) and name,
        // diagnosis, doctor name / specialization, cabin. :Search is "%text%" or NULL.
        private const string SearchWhere = @"
            WHERE   :Search IS NULL
               OR   'H' + FORMAT(r.Id, '0000') LIKE :Search
               OR   'P' + FORMAT(r.PatientId, '0000') LIKE :Search
               OR   p.FullName LIKE :Search
               OR   r.Diagnosis LIKE :Search
               OR   d.FullName LIKE :Search
               OR   d.Specialization LIKE :Search
               OR   r.CabinNo LIKE :Search";

        // Sortable list columns (DataTables column name → SQL). Days and Due are worked
        // out in C# from the bill, so they are not sortable.
        private static readonly Dictionary<string, string> SortColumns = new()
        {
            ["registryCode"] = "r.Id",
            ["patientDisplay"] = "p.FullName",
            ["admitDate"] = "r.AdmitDate",
            ["diagnosis"] = "r.Diagnosis",
            ["doctorDisplay"] = "d.FullName",
            ["cabinNo"] = "r.CabinNo",
            ["cabinFeePerDay"] = "r.CabinFeePerDay",
            ["doctorFee"] = "r.DoctorFee",
            ["releaseDate"] = "r.ReleaseDate",
            ["statusText"] = "r.Status",
            ["paidAmount"] = "r.PaidAmount"
        };

        private readonly ISession _session;

        public PatientRegistryRepository(ISession session)
        {
            _session = session;
        }

        /// <summary>
        /// Query 1: counts (matching + all). Query 2: the rows of the page (OFFSET/FETCH).
        /// A page past the end is moved back to the last page.
        /// </summary>
        public async Task<PagedResult<PatientRegistry>> GetPagedAsync(PageRequest request)
        {
            var like = SqlPaging.LikePattern(request.Search);

            IQuery countQuery = _session.CreateSQLQuery(@"
                    SELECT  COUNT(*) AS TotalCount,
                            (SELECT COUNT(*) FROM dbo.PatientRegistry) AS AllCount
                    FROM    dbo.PatientRegistry r
                            INNER JOIN dbo.Patient p ON p.Id = r.PatientId
                            INNER JOIN dbo.Doctors d ON d.Id = r.DoctorId" + SearchWhere + ";")
                .SetParameter("Search", like, NHibernateUtil.String)
                .SetResultTransformer(Transformers.AliasToBean<PageCountRow>());

            var counts = await countQuery.UniqueResultAsync<PageCountRow>();
            var page = SqlPaging.ClampPage(request.Page, request.PageSize, counts.TotalCount);

            IQuery pageQuery = _session.CreateSQLQuery(
                    SelectWithJoins + SearchWhere + @"
                    " + SqlPaging.OrderBy(request, SortColumns, "r.Id") + @"
                    OFFSET :Skip ROWS FETCH NEXT :Take ROWS ONLY;")
                .SetParameter("Search", like, NHibernateUtil.String)
                .SetParameter("Skip", (page - 1) * request.PageSize, NHibernateUtil.Int32)
                .SetParameter("Take", request.PageSize, NHibernateUtil.Int32)
                .SetResultTransformer(Transformers.AliasToBean<PatientRegistry>());

            return new PagedResult<PatientRegistry>
            {
                Items = await pageQuery.ListAsync<PatientRegistry>(),
                Page = page,
                PageSize = request.PageSize,
                TotalCount = counts.TotalCount,
                AllCount = counts.AllCount
            };
        }

        /// <summary>
        /// Medical Tests registry dropdown: only the 4 columns it shows (code is built from Id).
        /// </summary>
        public async Task<IEnumerable<RegistryDropdownDto>> GetDropdownByStatusAsync(int status)
        {
            const string sql = @"
                SELECT  r.Id, p.FullName AS PatientName, r.AdmitDate, r.Diagnosis
                FROM    dbo.PatientRegistry r
                        INNER JOIN dbo.Patient p ON p.Id = r.PatientId
                WHERE   r.Status = :Status
                ORDER BY r.Id;";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("Status", status, NHibernateUtil.Int32)
                .SetResultTransformer(Transformers.AliasToBean<DropdownRow>());

            var rows = await query.ListAsync<DropdownRow>();
            return rows.Select(r => new RegistryDropdownDto
                       {
                           Id = r.Id,
                           RegistryCode = $"H{r.Id:D4}",
                           PatientName = r.PatientName,
                           AdmitDate = DateDisplay.Format(r.AdmitDate),
                           Diagnosis = r.Diagnosis
                       })
                       .ToList();
        }

        public async Task<RegistryBillInfo?> GetBillInfoAsync(long id)
        {
            const string sql = @"
                SELECT  r.AdmitDate, r.CabinFeePerDay, r.DoctorFee, r.OtherCharges, r.PaidAmount,
                        ISNULL((SELECT SUM(mt.TestAmount) FROM dbo.MedicalTests mt WHERE mt.RegistryId = r.Id), 0) AS TestsTotal
                FROM    dbo.PatientRegistry r
                WHERE   r.Id = :Id;";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("Id", id, NHibernateUtil.Int64)
                .SetResultTransformer(Transformers.AliasToBean<RegistryBillInfo>());

            return await query.UniqueResultAsync<RegistryBillInfo?>();
        }

        public async Task<bool> IsBeforeAdmitDateAsync(long id, DateTime date)
        {
            const string sql = @"
                SELECT TOP 1 1 AS Found
                FROM   dbo.PatientRegistry
                WHERE  Id = :Id AND :Date < CAST(AdmitDate AS DATE);";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("Id", id, NHibernateUtil.Int64)
                .SetParameter("Date", date.Date, NHibernateUtil.Date)
                .SetResultTransformer(Transformers.AliasToBean<ExistsRow>());

            var row = await query.UniqueResultAsync<ExistsRow?>();
            return row is not null;   // a row = found
        }

        public async Task<bool> ExistsAsync(long id)
        {
            const string sql = @"
                SELECT TOP 1 1 AS Found
                FROM   dbo.PatientRegistry WHERE Id = :Id;";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("Id", id, NHibernateUtil.Int64)
                .SetResultTransformer(Transformers.AliasToBean<ExistsRow>());

            var row = await query.UniqueResultAsync<ExistsRow?>();
            return row is not null;   // a row = found
        }

        public async Task<bool> HasStatusAsync(long id, int status)
        {
            const string sql = @"
                SELECT TOP 1 1 AS Found
                FROM   dbo.PatientRegistry WHERE Id = :Id AND Status = :Status;";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("Id", id, NHibernateUtil.Int64)
                .SetParameter("Status", status, NHibernateUtil.Int32)
                .SetResultTransformer(Transformers.AliasToBean<ExistsRow>());

            var row = await query.UniqueResultAsync<ExistsRow?>();
            return row is not null;   // a row = found
        }

        public async Task InsertAsync(PatientRegistry registry)
        {
            const string sql = @"
                INSERT INTO dbo.PatientRegistry
                    (PatientId, DoctorId, AdmitDate, Diagnosis, CabinNo, CabinFeePerDay,
                     DoctorFee, OtherCharges, PaidAmount, ReleaseDate, Status, CreationTime, ModificationTime)
                VALUES
                    (:PatientId, :DoctorId, :AdmitDate, :Diagnosis, :CabinNo, :CabinFeePerDay,
                     :DoctorFee, :OtherCharges, :PaidAmount, NULL, :Status, GETDATE(), GETDATE());";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("PatientId", registry.PatientId, NHibernateUtil.Int64)
                .SetParameter("DoctorId", registry.DoctorId, NHibernateUtil.Int32)
                .SetParameter("AdmitDate", registry.AdmitDate, NHibernateUtil.DateTime)
                .SetParameter("Diagnosis", registry.Diagnosis, NHibernateUtil.AnsiString)
                .SetParameter("CabinNo", registry.CabinNo, NHibernateUtil.AnsiString)
                .SetParameter("CabinFeePerDay", registry.CabinFeePerDay, NHibernateUtil.Decimal)
                .SetParameter("DoctorFee", registry.DoctorFee, NHibernateUtil.Decimal)
                .SetParameter("OtherCharges", registry.OtherCharges, NHibernateUtil.Decimal)
                .SetParameter("PaidAmount", registry.PaidAmount, NHibernateUtil.Decimal)
                .SetParameter("Status", registry.Status, NHibernateUtil.Int32);

            await query.ExecuteUpdateAsync();
        }

        public async Task<bool> PatientHasStatusAsync(long patientId, int status)
        {
            const string sql = @"
                SELECT TOP 1 1 AS Found
                FROM   dbo.PatientRegistry WHERE PatientId = :PatientId AND Status = :Status;";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("PatientId", patientId, NHibernateUtil.Int64)
                .SetParameter("Status", status, NHibernateUtil.Int32)
                .SetResultTransformer(Transformers.AliasToBean<ExistsRow>());

            var row = await query.UniqueResultAsync<ExistsRow?>();
            return row is not null;   // a row = found
        }

        public async Task<bool> CabinHasStatusAsync(string cabinNo, int status)
        {
            const string sql = @"
                SELECT TOP 1 1 AS Found
                FROM   dbo.PatientRegistry WHERE CabinNo = :CabinNo AND Status = :Status;";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("CabinNo", cabinNo, NHibernateUtil.AnsiString)
                .SetParameter("Status", status, NHibernateUtil.Int32)
                .SetResultTransformer(Transformers.AliasToBean<ExistsRow>());

            var row = await query.UniqueResultAsync<ExistsRow?>();
            return row is not null;   // a row = found
        }

        /// <summary>
        /// Sets release date and status, and adds the payment to PaidAmount.
        /// Only updates a row still in expectedStatus, so the same admission
        /// cannot be released twice. Returns false if no row was updated.
        /// </summary>
        public async Task<bool> ReleaseAsync(long id, DateTime releaseDate, int newStatus, decimal payment,
            DateTime? dateOfDeath, string? reasonOfDeath, int expectedStatus)
        {
            const string sql = @"
                UPDATE dbo.PatientRegistry
                SET    ReleaseDate      = :ReleaseDate,
                       Status           = :NewStatus,
                       PaidAmount       = PaidAmount + :Payment,
                       DateOfDeath      = :DateOfDeath,
                       ReasonOfDeath    = :ReasonOfDeath,
                       ModificationTime = GETDATE()
                WHERE  Id = :Id AND Status = :ExpectedStatus;";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("Id", id, NHibernateUtil.Int64)
                .SetParameter("ReleaseDate", releaseDate, NHibernateUtil.DateTime)
                .SetParameter("NewStatus", newStatus, NHibernateUtil.Int32)
                .SetParameter("Payment", payment, NHibernateUtil.Decimal)
                .SetParameter("DateOfDeath", dateOfDeath?.Date, NHibernateUtil.Date)
                .SetParameter("ReasonOfDeath", reasonOfDeath, NHibernateUtil.AnsiString)
                .SetParameter("ExpectedStatus", expectedStatus, NHibernateUtil.Int32);

            return await query.ExecuteUpdateAsync() == 1;
        }

        // ---------- Row shapes for AliasToBean (aliases = property names) ----------
        private sealed class DropdownRow
        {
            public long Id { get; set; }
            public string PatientName { get; set; } = string.Empty;
            public DateTime AdmitDate { get; set; }
            public string Diagnosis { get; set; } = string.Empty;
        }

        private sealed class ExistsRow
        {
            public int Found { get; set; }
        }
    }
}
