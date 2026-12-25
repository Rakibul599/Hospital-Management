using HospitalManagement.Models.DTOs;
using HospitalManagement.Models.Enums;
using HospitalManagement.Services;
using NHibernate;
using NHibernate.Transform;
using ISession = NHibernate.ISession;

namespace HospitalManagement.Repositories
{
    public interface IPatientReportRepository
    {
        /// <summary>Report rows + summary cards + grand total. Bill and totals are calculated in SQL.</summary>
        Task<PatientReportDto> GetReportAsync(
            DateTime? fromDate, DateTime? toDate, int? status, bool? hasDue,
            DateTime now, int admittedStatus, int deceasedStatus, PageRequest page);

        /// <summary>Full report of one registry (Details page), or null if it does not exist.</summary>
        Task<PatientDetailDto?> GetDetailAsync(long registryId, DateTime now);
    }

    /// <summary>
    /// Patient Report data access: raw SQL through NHibernate IQuery; rows become
    /// row objects with SetResultTransformer(AliasToBean) (aliases = property names),
    /// then display DTOs.
    /// </summary>
    public class PatientReportRepository : IPatientReportRepository
    {
        /// <summary>
        /// With a To date the report shows each registry as it was at the end of that day
        /// (:Cutoff = the day after To date): release and status, days stayed (up to :Now,
        /// which is To date when it is before today), tests and payments made by then.
        /// BR-16: a registry is shown when its admit date OR its release date is in the range
        /// (both ends included); From date does not cut payments.
        /// </summary>
        private static string BuildReportCte(DateTime? fromDate, DateTime? toDate, int? status)
        {
            var admitConditions = new List<string>();
            var releaseConditions = new List<string>();
            if (fromDate is not null)
            {
                admitConditions.Add("r.AdmitDate >= :FromDate");
                releaseConditions.Add("r.ReleaseDate >= :FromDate");
            }
            if (toDate is not null)
            {
                admitConditions.Add("r.AdmitDate < DATEADD(DAY, 1, :ToDate)");
                releaseConditions.Add("r.ReleaseDate < DATEADD(DAY, 1, :ToDate)");
            }

            var baseWhere = string.Empty;
            if (admitConditions.Count > 0)
                baseWhere = $"WHERE ({string.Join(" AND ", admitConditions)}) OR ({string.Join(" AND ", releaseConditions)})";

            // Release / status as of the cutoff: released after To date = still admitted then
            var releaseExpr = "r.ReleaseDate";
            var statusExpr = "r.Status";
            var txWhere = string.Empty;
            var testWhere = string.Empty;
            if (toDate is not null)
            {
                releaseExpr = "CASE WHEN r.ReleaseDate < :Cutoff THEN r.ReleaseDate END";
                statusExpr = "CASE WHEN r.ReleaseDate >= :Cutoff THEN :AdmittedStatus ELSE r.Status END";
                txWhere = "WHERE PaymentDate < :Cutoff";
                testWhere = "WHERE TestDate < :Cutoff";
            }

            // Status filter is on the status as of the cutoff
            var reportWhere = string.Empty;
            if (status is not null)
                reportWhere = "WHERE x.Status = :Status";

            return $@"
                WITH Base AS (
                    SELECT  r.Id            AS RegistryId,
                            r.SerialId      AS RegistrySerialId,
                            r.PatientId,
                            p.SerialId      AS PatientSerialId,
                            p.FullName      AS PatientName,
                            p.Age,
                            p.Gender,
                            r.Diagnosis,
                            d.FullName      AS DoctorName,
                            d.Specialization AS DoctorSpecialization,
                            r.CabinNo,
                            r.AdmitDate,
                            rs.ReleaseDate,
                            rs.Status,
                            r.CabinFeePerDay,
                            r.DoctorFee,
                            r.OtherCharges,
                            ISNULL(tx.PaidAmount, 0) AS PaidAmount,
                            ISNULL(t.TestCount, 0)   AS TestCount,
                            ISNULL(t.TestTotal, 0)   AS TestTotal,
                            DATEDIFF(DAY, r.AdmitDate, ISNULL(rs.ReleaseDate, :Now)) + 1 AS DayDiff   -- admit and end day both counted
                    FROM    dbo.PatientRegistry r
                            INNER JOIN dbo.Patient p ON p.Id = r.PatientId
                            INNER JOIN dbo.Doctors d ON d.Id = r.DoctorId
                            CROSS APPLY (SELECT {releaseExpr} AS ReleaseDate, {statusExpr} AS Status) rs
                            LEFT JOIN (
                                SELECT  RegistryId, SUM(Amount) AS PaidAmount
                                FROM    dbo.Transactions
                                {txWhere}
                                GROUP BY RegistryId
                            ) tx ON tx.RegistryId = r.Id
                            LEFT JOIN (
                                SELECT  RegistryId, COUNT(*) AS TestCount, SUM(TestAmount) AS TestTotal
                                FROM    dbo.MedicalTests
                                {testWhere}
                                GROUP BY RegistryId
                            ) t ON t.RegistryId = r.Id
                    {baseWhere}
                ),
                Bill AS (
                    SELECT  b.*,
                            b.CabinFeePerDay * CASE WHEN b.DayDiff < 1 THEN 1 ELSE b.DayDiff END
                              + b.DoctorFee + b.OtherCharges + b.TestTotal AS TotalBill
                    FROM    Base b
                ),
                Report AS (
                    SELECT  x.*,
                            CASE WHEN x.TotalBill - x.PaidAmount > 0 THEN x.TotalBill - x.PaidAmount ELSE 0 END AS DueAmount
                    FROM    Bill x
                    {reportWhere}
                )";
        }

        private readonly ISession _session;

        public PatientReportRepository(ISession session)
        {
            _session = session;
        }

        // Sortable report columns (DataTables column name → Report CTE column)
        private static readonly Dictionary<string, string> SortColumns = new()
        {
            ["patientCode"] = "PatientSerialId",
            ["age"] = "Age"
        };

        /// <summary>
        /// Summary cards cover all records (no filter); grand total covers the shown rows
        /// (filter + search). Query 1: grand total. Query 2: summary cards.
        /// Query 3: paged rows (COUNT(*) OVER() only for "go to last page").
        /// </summary>
        public async Task<PatientReportDto> GetReportAsync(
            DateTime? fromDate, DateTime? toDate, int? status, bool? hasDue,
            DateTime now, int admittedStatus, int deceasedStatus, PageRequest page)
        {
            var pageNo = page.Page;
            if (pageNo < 1) pageNo = 1;

            var pageSize = page.PageSize;
            if (pageSize < 1) pageSize = PageRequest.DefaultPageSize;
            if (pageSize > 100) pageSize = 100;

            var search = page.Search?.Trim();
            if (string.IsNullOrEmpty(search) == false && search.Length > PageRequest.MaxSearchLength)
                search = search[..PageRequest.MaxSearchLength];
            var like = SqlPaging.LikePattern(search);

            var cte = BuildReportCte(fromDate, toDate, status);

            var reportConditions = new List<string>();
            if (hasDue is not null)
            {
                if (hasDue.Value)
                    reportConditions.Add("DueAmount > 0");
                else
                    reportConditions.Add("DueAmount = 0");
            }

            var paymentWhere = string.Empty;
            if (reportConditions.Count > 0)
                paymentWhere = "WHERE " + string.Join(" AND ", reportConditions);

            // Search over the shown columns (null = no search)
            string? searchCondition = null;
            if (string.IsNullOrEmpty(like) == false)
                searchCondition = "('P' + CAST(PatientSerialId AS VARCHAR(20)) LIKE :Search OR PatientName LIKE :Search OR 'H' + CAST(RegistrySerialId AS VARCHAR(20)) LIKE :Search OR Diagnosis LIKE :Search OR DoctorName LIKE :Search OR DoctorSpecialization LIKE :Search OR CabinNo LIKE :Search)";

            // 1) Grand total of the shown rows (filter + search), 2) summary cards of all records
            var t = await GetTotalsAsync(cte, paymentWhere, searchCondition, like,
                fromDate, toDate, status, now, admittedStatus, deceasedStatus);
            var all = await GetTotalsAsync(BuildReportCte(null, null, null), string.Empty, null, null,
                null, null, null, now, admittedStatus, deceasedStatus);

            // 3) The rows of the page + TotalCount in a single query
            if (searchCondition is not null)
                reportConditions.Add(searchCondition);

            var rowsWhere = string.Empty;
            if (reportConditions.Count > 0)
                rowsWhere = "WHERE " + string.Join(" AND ", reportConditions);

            var rowsSql = $@"
                {cte}
                SELECT  RegistryId, RegistrySerialId, PatientId, PatientSerialId, PatientName, Age, Gender, Diagnosis,
                        DoctorName, DoctorSpecialization, CabinNo, AdmitDate, ReleaseDate,
                        Status, TestCount, TestTotal, TotalBill, PaidAmount, DueAmount,
                        COUNT(*) OVER() AS TotalCount
                FROM    Report
                {rowsWhere}
                {SqlPaging.OrderBy(page, SortColumns, "RegistryId")}
                OFFSET :Skip ROWS FETCH NEXT :Take ROWS ONLY;";

            var rows = await ListReportRowsAsync(rowsSql, like, fromDate, toDate, status, now, admittedStatus,
                SqlPaging.Skip(pageNo, pageSize), pageSize);

            // A page past the end (e.g. "go to last page") becomes the last page
            if (rows.Count == 0 && pageNo > 1)
            {
                pageNo = SqlPaging.ClampPage(pageNo, pageSize, t.Records);
                if (t.Records > 0)
                    rows = await ListReportRowsAsync(rowsSql, like, fromDate, toDate, status, now, admittedStatus,
                        SqlPaging.Skip(pageNo, pageSize), pageSize);
            }

            return new PatientReportDto
            {
                Rows = new PagedResult<PatientReportRowDto>
                {
                    Items = rows.Select(ToRowDto).ToList(),
                    Page = pageNo,
                    PageSize = pageSize,
                    TotalCount = t.Records,     // after search
                    AllCount = t.AllRecords     // before search
                },
                Summary = new PatientReportSummaryDto
                {
                    TotalPatients = all.TotalPatients,
                    CurrentlyAdmitted = all.CurrentlyAdmitted,
                    Deceased = all.Deceased,
                    TotalBilled = all.TotalBill,
                    TotalPaid = all.Paid,
                    TotalDue = all.Due
                },
                GrandTotal = new PatientReportTotalDto
                {
                    Records = t.Records,
                    Tests = t.Tests,
                    TestTotal = t.TestTotal,
                    TotalBill = t.TotalBill,
                    Paid = t.Paid,
                    Due = t.Due
                }
            };
        }

        /// <summary>
        /// One totals row over the report CTE: the grand total (with filter + search) or the
        /// summary cards (no filter). Each row is marked M = 1 when it matches the search;
        /// the totals add only those rows, AllRecords counts every row of the filter.
        /// </summary>
        private async Task<TotalsRow> GetTotalsAsync(string cte, string where, string? searchCondition, string? like,
            DateTime? fromDate, DateTime? toDate, int? status, DateTime now, int admittedStatus, int deceasedStatus)
        {
            var match = "1 = 1";
            if (searchCondition is not null)
                match = searchCondition;

            var sql = $@"
                {cte}
                SELECT  COUNT(*)                                                                        AS AllRecords,
                        ISNULL(SUM(m.M), 0)                                                             AS Records,
                        COUNT(DISTINCT CASE WHEN m.M = 1 THEN PatientId END)                            AS TotalPatients,
                        ISNULL(SUM(CASE WHEN m.M = 1 AND Status = :AdmittedStatus THEN 1 ELSE 0 END), 0) AS CurrentlyAdmitted,
                        ISNULL(SUM(CASE WHEN m.M = 1 AND Status = :DeceasedStatus THEN 1 ELSE 0 END), 0) AS Deceased,
                        ISNULL(SUM(m.M * TestCount), 0)                                                 AS Tests,
                        ISNULL(SUM(m.M * TestTotal), 0)                                                 AS TestTotal,
                        ISNULL(SUM(m.M * TotalBill), 0)                                                 AS TotalBill,
                        ISNULL(SUM(m.M * PaidAmount), 0)                                                AS Paid,
                        ISNULL(SUM(m.M * DueAmount), 0)                                                 AS Due
                FROM    Report
                        CROSS APPLY (SELECT CASE WHEN {match} THEN 1 ELSE 0 END AS M) m
                {where};";

            IQuery query = SetFilter(_session.CreateSQLQuery(sql), fromDate, toDate, status, now, admittedStatus)
                .SetParameter("AdmittedStatus", admittedStatus, NHibernateUtil.Int32)
                .SetParameter("DeceasedStatus", deceasedStatus, NHibernateUtil.Int32)
                .SetResultTransformer(Transformers.AliasToBean<TotalsRow>());

            if (searchCondition is not null)
                query.SetParameter("Search", like, NHibernateUtil.String);

            return await query.UniqueResultAsync<TotalsRow>();
        }

        /// <summary>One page of report rows (OFFSET :Skip / FETCH :Take), with the search when given.</summary>
        private async Task<IList<ReportRow>> ListReportRowsAsync(string sql, string? like,
            DateTime? fromDate, DateTime? toDate, int? status, DateTime now, int admittedStatus, long skip, int take)
        {
            IQuery query = SetFilter(_session.CreateSQLQuery(sql), fromDate, toDate, status, now, admittedStatus)
                .SetParameter("Skip", skip, NHibernateUtil.Int64)
                .SetParameter("Take", take, NHibernateUtil.Int32)
                .SetResultTransformer(Transformers.AliasToBean<ReportRow>());

            if (string.IsNullOrEmpty(like) == false)
                query.SetParameter("Search", like, NHibernateUtil.String);

            return await query.ListAsync<ReportRow>();
        }

        // Report filter parameters (only bind parameters present in the SQL)
        // :Now = end of the bill (To date when it is before today); :Cutoff = the day after To date
        private static IQuery SetFilter(IQuery query, DateTime? fromDate, DateTime? toDate,
            int? status, DateTime now, int admittedStatus)
        {
            var asOf = now;
            if (toDate is not null && toDate.Value.Date < now.Date)
                asOf = toDate.Value.Date;

            query.SetParameter("Now", asOf, NHibernateUtil.DateTime);
            if (fromDate is not null) query.SetParameter("FromDate", fromDate.Value.Date, NHibernateUtil.Date);
            if (toDate is not null)
            {
                query.SetParameter("ToDate", toDate.Value.Date, NHibernateUtil.Date);
                query.SetParameter("Cutoff", toDate.Value.Date.AddDays(1), NHibernateUtil.DateTime);
                query.SetParameter("AdmittedStatus", admittedStatus, NHibernateUtil.Int32);
            }
            if (status is not null) query.SetParameter("Status", status.Value, NHibernateUtil.Int32);
            return query;
        }

        public async Task<PatientDetailDto?> GetDetailAsync(long registryId, DateTime now)
        {
            // 1) The registry with its bill
            const string detailSql = @"
                SELECT  r.Id            AS RegistryId,
                        r.SerialId      AS RegistrySerialId,
                        r.PatientId,
                        p.SerialId      AS PatientSerialId,
                        p.FullName      AS PatientName,
                        p.Age,
                        p.Gender,
                        p.BloodGroup,
                        p.Phone,
                        p.Address,
                        p.EmergencyContract,
                        r.Diagnosis,
                        d.FullName      AS DoctorName,
                        d.Specialization AS DoctorSpecialization,
                        r.CabinNo,
                        r.CabinFeePerDay,
                        r.DoctorFee,
                        r.OtherCharges,
                        ISNULL(tx.PaidAmount, 0) AS PaidAmount,
                        r.AdmitDate,
                        r.ReleaseDate,
                        r.Status,
                        r.DateOfDeath,
                        r.ReasonOfDeath,
                        dy.Days,
                        ISNULL(t.TestCount, 0) AS TestCount,
                        ISNULL(t.TestTotal, 0) AS TestTotal,
                        ct.CabinTotal,
                        tb.TotalBill,
                        CASE WHEN tb.TotalBill - ISNULL(tx.PaidAmount, 0) > 0 THEN tb.TotalBill - ISNULL(tx.PaidAmount, 0) ELSE 0 END AS DueAmount
                FROM    dbo.PatientRegistry r
                        INNER JOIN dbo.Patient p ON p.Id = r.PatientId
                        INNER JOIN dbo.Doctors d ON d.Id = r.DoctorId
                        LEFT JOIN (
                            SELECT  RegistryId, SUM(Amount) AS PaidAmount
                            FROM    dbo.Transactions
                            WHERE   RegistryId = :RegistryId
                            GROUP BY RegistryId
                        ) tx ON tx.RegistryId = r.Id
                        LEFT JOIN (
                            SELECT  RegistryId, COUNT(*) AS TestCount, SUM(TestAmount) AS TestTotal
                            FROM    dbo.MedicalTests
                            WHERE   RegistryId = :RegistryId
                            GROUP BY RegistryId
                        ) t ON t.RegistryId = r.Id
                        CROSS APPLY (SELECT DATEDIFF(DAY, r.AdmitDate, ISNULL(r.ReleaseDate, :Now)) + 1 AS DayDiff) dd   -- admit and end day both counted
                        CROSS APPLY (SELECT CASE WHEN dd.DayDiff < 1 THEN 1 ELSE dd.DayDiff END AS Days) dy
                        CROSS APPLY (SELECT r.CabinFeePerDay * dy.Days AS CabinTotal) ct
                        CROSS APPLY (SELECT ct.CabinTotal + r.DoctorFee + r.OtherCharges + ISNULL(t.TestTotal, 0) AS TotalBill) tb
                WHERE   r.Id = :RegistryId;";

            // 2) Its medical tests (shown columns only)
            const string testsSql = @"
                SELECT  m.Id, m.SerialId, c.TestName, m.TestDate, m.ResultRemarks, m.TestAmount
                FROM    dbo.MedicalTests m
                        INNER JOIN dbo.TestCatalog c ON c.Id = m.TestId
                WHERE   m.RegistryId = :RegistryId
                ORDER BY m.TestDate, m.Id;";

            IQuery detailQuery = _session.CreateSQLQuery(detailSql)
                .SetParameter("RegistryId", registryId, NHibernateUtil.Int64)
                .SetParameter("Now", now, NHibernateUtil.DateTime)
                .SetResultTransformer(Transformers.AliasToBean<DetailRow>());

            var row = await detailQuery.UniqueResultAsync<DetailRow?>();
            if (row is null)
                return null;

            IQuery testsQuery = _session.CreateSQLQuery(testsSql)
                .SetParameter("RegistryId", registryId, NHibernateUtil.Int64)
                .SetResultTransformer(Transformers.AliasToBean<DetailTestRow>());

            var tests = await testsQuery.ListAsync<DetailTestRow>();

            var detail = ToDetailDto(row);
            detail.Tests = tests.Select(x => new PatientDetailTestDto
                                {
                                    TestCode = $"T{x.SerialId}",
                                    TestName = x.TestName,
                                    TestDate = DateDisplay.Format(x.TestDate),
                                    ResultRemarks = x.ResultRemarks,
                                    TestAmount = x.TestAmount
                                })
                                .ToList();
            return detail;
        }

        // ---------------------------------------------------------------
        // Row → DTO (display values: H0001, P0001, "Male", "B+", "20 Dec 2026")
        // ---------------------------------------------------------------
        private static PatientReportRowDto ToRowDto(ReportRow r) => new()
        {
            RegistryId = r.RegistryId,
            RegistryCode = $"H{r.RegistrySerialId}",
            PatientCode = $"P{r.PatientSerialId}",
            PatientName = r.PatientName,
            Age = r.Age,
            Gender = GenderText(r.Gender),
            Diagnosis = r.Diagnosis,
            DoctorDisplay = DoctorDisplay(r.DoctorName, r.DoctorSpecialization),
            CabinNo = r.CabinNo,
            AdmitDate = DateDisplay.Format(r.AdmitDate),
            ReleaseDate = r.ReleaseDate is DateTime rd ? DateDisplay.Format(rd) : null,
            Status = r.Status,
            StatusText = StatusText(r.Status),
            TestCount = r.TestCount,
            TestTotal = r.TestTotal,
            TotalBill = r.TotalBill,
            PaidAmount = r.PaidAmount,
            DueAmount = r.DueAmount
        };

        private static PatientDetailDto ToDetailDto(DetailRow r) => new()
        {
            RegistryId = r.RegistryId,
            RegistryCode = $"H{r.RegistrySerialId}",
            Status = r.Status,
            StatusText = StatusText(r.Status),

            PatientCode = $"P{r.PatientSerialId}",
            PatientName = r.PatientName,
            Age = r.Age,
            Gender = GenderText(r.Gender),
            BloodGroup = r.BloodGroup is int bg && Enum.IsDefined(typeof(BloodGroup), bg)
                ? ((BloodGroup)bg).ToDisplay()
                : null,
            Phone = r.Phone,
            Address = r.Address,
            EmergencyContract = r.EmergencyContract,

            Diagnosis = r.Diagnosis,
            DoctorDisplay = DoctorDisplay(r.DoctorName, r.DoctorSpecialization),
            CabinNo = r.CabinNo,
            CabinFeePerDay = r.CabinFeePerDay,
            AdmitDate = DateDisplay.Format(r.AdmitDate),
            ReleaseDate = r.ReleaseDate is DateTime rd ? DateDisplay.Format(rd) : null,
            Days = r.Days,
            DateOfDeath = r.DateOfDeath is DateTime dod ? DateDisplay.Format(dod.Date) : null,
            ReasonOfDeath = r.ReasonOfDeath,

            TestCount = r.TestCount,
            TestTotal = r.TestTotal,

            CabinTotal = r.CabinTotal,
            DoctorFee = r.DoctorFee,
            OtherCharges = r.OtherCharges,
            TotalBill = r.TotalBill,
            PaidAmount = r.PaidAmount,
            DueAmount = r.DueAmount
        };

        // "Dr. M. Rahman (Cardiology)", or just the name when there is no specialization
        private static string DoctorDisplay(string name, string? spec) =>
            string.IsNullOrWhiteSpace(spec) ? name : $"{name} ({spec})";

        private static string GenderText(int gender) =>
            Enum.IsDefined(typeof(Gender), gender) ? ((Gender)gender).ToString() : string.Empty;

        private static string StatusText(int status) =>
            Enum.IsDefined(typeof(RegistryStatus), status) ? ((RegistryStatus)status).ToString() : "Unknown";

        // ---------------------------------------------------------------
        // Row shapes for AliasToBean (aliases = property names)
        // ---------------------------------------------------------------
        private sealed class ReportRow
        {
            public long RegistryId { get; set; }
            public long RegistrySerialId { get; set; }
            public long PatientId { get; set; }
            public long PatientSerialId { get; set; }
            public string PatientName { get; set; } = string.Empty;
            public int Age { get; set; }
            public int Gender { get; set; }
            public string Diagnosis { get; set; } = string.Empty;
            public string DoctorName { get; set; } = string.Empty;
            public string? DoctorSpecialization { get; set; }
            public string CabinNo { get; set; } = string.Empty;
            public DateTime AdmitDate { get; set; }
            public DateTime? ReleaseDate { get; set; }
            public int Status { get; set; }
            public int TestCount { get; set; }
            public decimal TestTotal { get; set; }
            public decimal TotalBill { get; set; }
            public decimal PaidAmount { get; set; }
            public decimal DueAmount { get; set; }
            public int TotalCount { get; set; }
        }

        private sealed class TotalsRow
        {
            public int AllRecords { get; set; }
            public int Records { get; set; }
            public int TotalPatients { get; set; }
            public int CurrentlyAdmitted { get; set; }
            public int Deceased { get; set; }
            public int Tests { get; set; }
            public decimal TestTotal { get; set; }
            public decimal TotalBill { get; set; }
            public decimal Paid { get; set; }
            public decimal Due { get; set; }
        }

        private sealed class DetailRow
        {
            public long RegistryId { get; set; }
            public long RegistrySerialId { get; set; }
            public long PatientId { get; set; }
            public long PatientSerialId { get; set; }
            public string PatientName { get; set; } = string.Empty;
            public int Age { get; set; }
            public int Gender { get; set; }
            public int? BloodGroup { get; set; }
            public string? Phone { get; set; }
            public string? Address { get; set; }
            public string? EmergencyContract { get; set; }
            public string Diagnosis { get; set; } = string.Empty;
            public string DoctorName { get; set; } = string.Empty;
            public string? DoctorSpecialization { get; set; }
            public string CabinNo { get; set; } = string.Empty;
            public decimal CabinFeePerDay { get; set; }
            public decimal DoctorFee { get; set; }
            public decimal OtherCharges { get; set; }
            public decimal PaidAmount { get; set; }
            public DateTime AdmitDate { get; set; }
            public DateTime? ReleaseDate { get; set; }
            public int Status { get; set; }
            public DateTime? DateOfDeath { get; set; }
            public string? ReasonOfDeath { get; set; }
            public int Days { get; set; }
            public int TestCount { get; set; }
            public decimal TestTotal { get; set; }
            public decimal CabinTotal { get; set; }
            public decimal TotalBill { get; set; }
            public decimal DueAmount { get; set; }
        }

        private sealed class DetailTestRow
        {
            public long Id { get; set; }
            public long SerialId { get; set; }
            public string TestName { get; set; } = string.Empty;
            public DateTime TestDate { get; set; }
            public string? ResultRemarks { get; set; }
            public decimal TestAmount { get; set; }
        }
    }
}
