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
        Task<bool> PatientHasStatusAsync(long patientId, params int[] status);
        Task<bool> CabinHasStatusAsync(string cabinNo, int status);
        Task<bool> ReleaseAsync(long id, DateTime releaseDate, int newStatus, decimal payment, DateTime paymentDate,
            DateTime? dateOfDeath, string? reasonOfDeath, int expectedStatus, bool releaseRegistry);
    }

    /// <summary>
    /// PatientRegistry data access: raw SQL through NHibernate IQuery; rows become objects
    /// with SetResultTransformer(AliasToBean), so column aliases match property names.
    /// </summary>
    public class PatientRegistryRepository : IPatientRegistryRepository
    {
        // Sortable list columns (DataTables column name → SQL): SL only.
        private static readonly Dictionary<string, string> SortColumns = new()
        {
            ["registryCode"] = "r.SerialId"
        };

        private readonly ISession _session;

        public PatientRegistryRepository(ISession session)
        {
            _session = session;
        }

        /// <summary>
        /// One page of the Patient Registry list in a single query execution.
        /// </summary>
        public async Task<PagedResult<PatientRegistry>> GetPagedAsync(PageRequest request)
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
                whereSql = "WHERE ('H' + CAST(r.SerialId AS VARCHAR(20)) LIKE :Search OR 'P' + CAST(p.SerialId AS VARCHAR(20)) LIKE :Search OR p.FullName LIKE :Search OR r.Diagnosis LIKE :Search OR d.FullName LIKE :Search OR d.Specialization LIKE :Search OR r.CabinNo LIKE :Search)";
                countCols = "COUNT(*) OVER() AS TotalCount, (SELECT COUNT(*) FROM dbo.PatientRegistry) AS AllCount";
            }

            var sql = $@"
                SELECT  r.Id, r.SerialId, r.PatientId, r.DoctorId, r.AdmitDate, r.Diagnosis, r.CabinNo,
                        r.CabinFeePerDay, r.DoctorFee, r.OtherCharges,
                        ISNULL((SELECT SUM(tx.Amount) FROM dbo.Transactions tx WHERE tx.RegistryId = r.Id), 0) AS PaidAmount,
                        r.ReleaseDate, r.Status, r.CreationTime, r.ModificationTime,
                        r.DateOfDeath, r.ReasonOfDeath,
                        CONCAT('H', r.SerialId) AS RegistryCode,
                        CONCAT('P', p.SerialId, N' — ', p.FullName) AS PatientDisplay,
                        p.FullName       AS PatientName,
                        p.Age            AS PatientAge,
                        CASE WHEN NULLIF(TRIM(d.Specialization), N'') IS NULL
                             THEN d.FullName
                             ELSE CONCAT(d.FullName, N' (', d.Specialization, N')')
                        END              AS DoctorDisplay,
                        d.FullName       AS DoctorName,
                        d.Specialization AS DoctorSpecialization,
                        ISNULL((SELECT SUM(mt.TestAmount) FROM dbo.MedicalTests mt WHERE mt.RegistryId = r.Id), 0) AS TestsTotal,
                        {countCols}
                FROM    dbo.PatientRegistry r
                        INNER JOIN dbo.Patient p ON p.Id = r.PatientId
                        INNER JOIN dbo.Doctors d ON d.Id = r.DoctorId
                {whereSql}
                {SqlPaging.OrderBy(request, SortColumns, "r.Id")}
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

            return new PagedResult<PatientRegistry>
            {
                Items = rows,
                Page = page,
                PageSize = pageSize,
                TotalCount = total,
                AllCount = allCount
            };
        }

        /// <summary>One page of the list query (OFFSET :Skip / FETCH :Take), with the search when given.</summary>
        private async Task<IList<PatientRegistryPagedRow>> ListPageRowsAsync(string sql, string? like, long skip, int take)
        {
            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("Skip", skip, NHibernateUtil.Int64)
                .SetParameter("Take", take, NHibernateUtil.Int32)
                .SetResultTransformer(Transformers.AliasToBean<PatientRegistryPagedRow>());

            if (string.IsNullOrEmpty(like) == false)
                query.SetParameter("Search", like, NHibernateUtil.String);

            return await query.ListAsync<PatientRegistryPagedRow>();
        }

        /// <summary>
        /// Medical Tests registry dropdown: only the 4 columns it shows (code is built from Id).
        /// </summary>
        public async Task<IEnumerable<RegistryDropdownDto>> GetDropdownByStatusAsync(int status)
        {
            const string sql = @"
                SELECT  r.Id, CONCAT('H', r.SerialId) AS RegistryCode, p.FullName AS PatientName, r.AdmitDate, r.Diagnosis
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
                           RegistryCode = r.RegistryCode,
                           PatientName = r.PatientName,
                           AdmitDate = DateDisplay.Format(r.AdmitDate),
                           Diagnosis = r.Diagnosis
                       })
                       .ToList();
        }

        public async Task<RegistryBillInfo?> GetBillInfoAsync(long id)
        {
            const string sql = @"
                SELECT  r.AdmitDate, r.CabinFeePerDay, r.DoctorFee, r.OtherCharges,
                        ISNULL((SELECT SUM(tx.Amount) FROM dbo.Transactions tx WHERE tx.RegistryId = r.Id), 0) AS PaidAmount,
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
            const string insertRegistrySql = @"
                INSERT INTO dbo.PatientRegistry
                    (PatientId, DoctorId, AdmitDate, Diagnosis, CabinNo, CabinFeePerDay,
                     DoctorFee, OtherCharges, ReleaseDate, Status, CreationTime, ModificationTime)
                OUTPUT INSERTED.Id
                VALUES
                    (:PatientId, :DoctorId, :AdmitDate, :Diagnosis, :CabinNo, :CabinFeePerDay,
                     :DoctorFee, :OtherCharges, NULL, :Status, GETDATE(), GETDATE());";

            const string insertTxSql = @"
                INSERT INTO dbo.Transactions (RegistryId, Amount, PaymentDate)
                VALUES (:RegistryId, :Amount, :PaymentDate);";

            using var tx = _session.BeginTransaction();

            var registryId = await _session.CreateSQLQuery(insertRegistrySql)
                .SetParameter("PatientId", registry.PatientId, NHibernateUtil.Int64)
                .SetParameter("DoctorId", registry.DoctorId, NHibernateUtil.Int32)
                .SetParameter("AdmitDate", registry.AdmitDate, NHibernateUtil.DateTime)
                .SetParameter("Diagnosis", registry.Diagnosis, NHibernateUtil.AnsiString)
                .SetParameter("CabinNo", registry.CabinNo, NHibernateUtil.AnsiString)
                .SetParameter("CabinFeePerDay", registry.CabinFeePerDay, NHibernateUtil.Decimal)
                .SetParameter("DoctorFee", registry.DoctorFee, NHibernateUtil.Decimal)
                .SetParameter("OtherCharges", registry.OtherCharges, NHibernateUtil.Decimal)
                .SetParameter("Status", registry.Status, NHibernateUtil.Int32)
                .UniqueResultAsync<long>();

            if (registry.PaidAmount > 0)
            {
                await _session.CreateSQLQuery(insertTxSql)
                    .SetParameter("RegistryId", registryId, NHibernateUtil.Int64)
                    .SetParameter("Amount", registry.PaidAmount, NHibernateUtil.Decimal)
                    .SetParameter("PaymentDate", registry.AdmitDate, NHibernateUtil.DateTime)
                    .ExecuteUpdateAsync();
            }

            await tx.CommitAsync();
        }

        /// <summary>True if the patient has a registry in any of the given statuses.</summary>
        public async Task<bool> PatientHasStatusAsync(long patientId, params int[] status)
        {
            const string sql = @"
                SELECT TOP 1 1 AS Found
                FROM   dbo.PatientRegistry WHERE PatientId = :PatientId AND Status IN (:Status);";

            IQuery query = _session.CreateSQLQuery(sql)
                .SetParameter("PatientId", patientId, NHibernateUtil.Int64)
                .SetParameterList("Status", status, NHibernateUtil.Int32)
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
        /// Records the payment (if any) in dbo.Transactions, and if releaseRegistry is true
        /// sets ReleaseDate and Status on dbo.PatientRegistry, in one transaction.
        /// releaseRegistry false = partial payment: the registry stays Admitted.
        /// </summary>
        public async Task<bool> ReleaseAsync(long id, DateTime releaseDate, int newStatus, decimal payment, DateTime paymentDate,
            DateTime? dateOfDeath, string? reasonOfDeath, int expectedStatus, bool releaseRegistry)
        {
            const string insertTxSql = @"
                INSERT INTO dbo.Transactions (RegistryId, Amount, PaymentDate)
                VALUES (:RegistryId, :Amount, :PaymentDate);";

            const string releaseSql = @"
                UPDATE dbo.PatientRegistry
                SET    ReleaseDate      = :ReleaseDate,
                       Status           = :NewStatus,
                       DateOfDeath      = :DateOfDeath,
                       ReasonOfDeath    = :ReasonOfDeath,
                       ModificationTime = GETDATE()
                WHERE  Id = :Id AND Status = :ExpectedStatus;";

            using var tx = _session.BeginTransaction();

            if (releaseRegistry)
            {
                var updated = await _session.CreateSQLQuery(releaseSql)
                    .SetParameter("Id", id, NHibernateUtil.Int64)
                    .SetParameter("ReleaseDate", releaseDate, NHibernateUtil.DateTime)
                    .SetParameter("NewStatus", newStatus, NHibernateUtil.Int32)
                    .SetParameter("DateOfDeath", dateOfDeath?.Date, NHibernateUtil.Date)
                    .SetParameter("ReasonOfDeath", reasonOfDeath, NHibernateUtil.AnsiString)
                    .SetParameter("ExpectedStatus", expectedStatus, NHibernateUtil.Int32)
                    .ExecuteUpdateAsync();

                if (updated != 1)
                {
                    await tx.RollbackAsync();
                    return false;
                }
            }

            if (payment > 0)
            {
                await _session.CreateSQLQuery(insertTxSql)
                    .SetParameter("RegistryId", id, NHibernateUtil.Int64)
                    .SetParameter("Amount", payment, NHibernateUtil.Decimal)
                    .SetParameter("PaymentDate", paymentDate, NHibernateUtil.DateTime)
                    .ExecuteUpdateAsync();
            }

            await tx.CommitAsync();
            return true;
        }

        // ---------- Row shapes for AliasToBean (aliases = property names) ----------
        private sealed class DropdownRow
        {
            public long Id { get; set; }
            public string RegistryCode { get; set; } = string.Empty;
            public string PatientName { get; set; } = string.Empty;
            public DateTime AdmitDate { get; set; }
            public string Diagnosis { get; set; } = string.Empty;
        }

        private sealed class ExistsRow
        {
            public int Found { get; set; }
        }

        private sealed class PatientRegistryPagedRow : PatientRegistry
        {
            public int TotalCount { get; set; }
            public int AllCount { get; set; }
        }
    }
}
