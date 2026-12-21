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
        // Filtered admissions with their bill. Used by both report queries below.
        private const string ReportCte = @"
                WITH Base AS (
                    SELECT  r.Id            AS RegistryId,
                            r.PatientId,
                            p.FullName      AS PatientName,
                            p.Age,
                            p.Gender,
                            r.Diagnosis,
                            d.FullName      AS DoctorName,
                            d.Specialization AS DoctorSpecialization,
                            r.CabinNo,
                            r.AdmitDate,
                            r.ReleaseDate,
                            r.Status,
                            r.CabinFeePerDay,
                            r.DoctorFee,
                            r.OtherCharges,
                            r.PaidAmount,
                            ISNULL(t.TestCount, 0) AS TestCount,
                            ISNULL(t.TestTotal, 0) AS TestTotal,
                            DATEDIFF(DAY, r.AdmitDate, ISNULL(r.ReleaseDate, :Now)) AS DayDiff
                    FROM    dbo.PatientRegistry r
                            INNER JOIN dbo.Patient p ON p.Id = r.PatientId
                            INNER JOIN dbo.Doctors d ON d.Id = r.DoctorId
                            LEFT JOIN (
                                SELECT  RegistryId, COUNT(*) AS TestCount, SUM(TestAmount) AS TestTotal
                                FROM    dbo.MedicalTests
                                GROUP BY RegistryId
                            ) t ON t.RegistryId = r.Id
                    WHERE   (:FromDate IS NULL OR r.AdmitDate >= :FromDate)
                      AND   (:ToDate   IS NULL OR r.AdmitDate <  DATEADD(DAY, 1, :ToDate))
                      AND   (:Status   IS NULL OR r.Status = :Status)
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
                )";

        private const string PaymentWhere = @"
                WHERE   (:HasDue IS NULL
                         OR (:HasDue = 1 AND DueAmount > 0)
                         OR (:HasDue = 0 AND DueAmount = 0))";

        private readonly ISession _session;

        public PatientReportRepository(ISession session)
        {
            _session = session;
        }

        // Report table search (on top of the filter): patient code (P0001) and name,
        // registry code (H0001), diagnosis, doctor, cabin. :Search is "%text%" or NULL.
        private const string SearchAnd = @"
                  AND   (:Search IS NULL
                         OR 'P' + FORMAT(PatientId, '0000') LIKE :Search
                         OR PatientName LIKE :Search
                         OR 'H' + FORMAT(RegistryId, '0000') LIKE :Search
                         OR Diagnosis LIKE :Search
                         OR DoctorName LIKE :Search
                         OR DoctorSpecialization LIKE :Search
                         OR CabinNo LIKE :Search)";

        // Sortable report columns (DataTables column name → Report CTE column)
        private static readonly Dictionary<string, string> SortColumns = new()
        {
            ["patientCode"] = "PatientId",
            ["patientName"] = "PatientName",
            ["age"] = "Age",
            ["gender"] = "Gender",
            ["registryCode"] = "RegistryId",
            ["diagnosis"] = "Diagnosis",
            ["doctorDisplay"] = "DoctorName",
            ["cabinNo"] = "CabinNo",
            ["admitDate"] = "AdmitDate",
            ["releaseDate"] = "ReleaseDate",
            ["statusText"] = "Status",
            ["testCount"] = "TestCount",
            ["testTotal"] = "TestTotal",
            ["totalBill"] = "TotalBill",
            ["paidAmount"] = "PaidAmount",
            ["dueAmount"] = "DueAmount"
        };

        /// <summary>
        /// Summary + grand total cover the whole filtered report (search does not change them).
        /// The rows are one page of the filtered report, narrowed by the search text.
        /// Query 1: summary / totals. Query 2: count after search (only when searching).
        /// Query 3: the rows of the page (OFFSET/FETCH).
        /// </summary>
        public async Task<PatientReportDto> GetReportAsync(
            DateTime? fromDate, DateTime? toDate, int? status, bool? hasDue,
            DateTime now, int admittedStatus, int deceasedStatus, PageRequest page)
        {
            var like = SqlPaging.LikePattern(page.Search);

            // 1) Summary cards + grand total (one row)
            const string totalsSql = ReportCte + @"
                SELECT  COUNT(*)                                                    AS Records,
                        COUNT(DISTINCT PatientId)                                   AS TotalPatients,
                        ISNULL(SUM(CASE WHEN Status = :AdmittedStatus THEN 1 ELSE 0 END), 0) AS CurrentlyAdmitted,
                        ISNULL(SUM(CASE WHEN Status = :DeceasedStatus THEN 1 ELSE 0 END), 0) AS Deceased,
                        ISNULL(SUM(TestCount), 0)                                   AS Tests,
                        ISNULL(SUM(TestTotal), 0)                                   AS TestTotal,
                        ISNULL(SUM(TotalBill), 0)                                   AS TotalBill,
                        ISNULL(SUM(PaidAmount), 0)                                  AS Paid,
                        ISNULL(SUM(DueAmount), 0)                                   AS Due
                FROM    Report" + PaymentWhere + ";";

            IQuery totalsQuery = SetFilter(_session.CreateSQLQuery(totalsSql), fromDate, toDate, status, hasDue, now)
                .SetParameter("AdmittedStatus", admittedStatus, NHibernateUtil.Int32)
                .SetParameter("DeceasedStatus", deceasedStatus, NHibernateUtil.Int32)
                .SetResultTransformer(Transformers.AliasToBean<TotalsRow>());

            var t = await totalsQuery.UniqueResultAsync<TotalsRow>();

            // 2) Rows left after the search (no extra query without a search)
            var matching = t.Records;
            if (like is not null)
            {
                IQuery countQuery = SetFilter(_session.CreateSQLQuery(
                        ReportCte + @"
                        SELECT  COUNT(*) AS TotalCount, 0 AS AllCount
                        FROM    Report" + PaymentWhere + SearchAnd + ";"),
                        fromDate, toDate, status, hasDue, now)
                    .SetParameter("Search", like, NHibernateUtil.String)
                    .SetResultTransformer(Transformers.AliasToBean<PageCountRow>());

                matching = (await countQuery.UniqueResultAsync<PageCountRow>()).TotalCount;
            }

            var pageNo = SqlPaging.ClampPage(page.Page, page.PageSize, matching);

            // 3) The rows of the page (only the columns the table shows)
            IQuery rowsQuery = SetFilter(_session.CreateSQLQuery(
                    ReportCte + @"
                    SELECT  RegistryId, PatientId, PatientName, Age, Gender, Diagnosis,
                            DoctorName, DoctorSpecialization, CabinNo, AdmitDate, ReleaseDate,
                            Status, TestCount, TestTotal, TotalBill, PaidAmount, DueAmount
                    FROM    Report" + PaymentWhere + SearchAnd + @"
                    " + SqlPaging.OrderBy(page, SortColumns, "RegistryId") + @"
                    OFFSET :Skip ROWS FETCH NEXT :Take ROWS ONLY;"),
                    fromDate, toDate, status, hasDue, now)
                .SetParameter("Search", like, NHibernateUtil.String)
                .SetParameter("Skip", (pageNo - 1) * page.PageSize, NHibernateUtil.Int32)
                .SetParameter("Take", page.PageSize, NHibernateUtil.Int32)
                .SetResultTransformer(Transformers.AliasToBean<ReportRow>());

            var rows = await rowsQuery.ListAsync<ReportRow>();

            return new PatientReportDto
            {
                Rows = new PagedResult<PatientReportRowDto>
                {
                    Items = rows.Select(ToRowDto).ToList(),
                    Page = pageNo,
                    PageSize = page.PageSize,
                    TotalCount = matching,
                    AllCount = t.Records
                },
                Summary = new PatientReportSummaryDto
                {
                    TotalPatients = t.TotalPatients,
                    CurrentlyAdmitted = t.CurrentlyAdmitted,
                    Deceased = t.Deceased,
                    TotalBilled = t.TotalBill,
                    TotalPaid = t.Paid,
                    TotalDue = t.Due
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

        // Report filter parameters (used by both report queries)
        private static IQuery SetFilter(IQuery query, DateTime? fromDate, DateTime? toDate,
            int? status, bool? hasDue, DateTime now) =>
            query.SetParameter("FromDate", fromDate?.Date, NHibernateUtil.Date)
                 .SetParameter("ToDate", toDate?.Date, NHibernateUtil.Date)
                 .SetParameter("Status", status, NHibernateUtil.Int32)
                 .SetParameter("HasDue", hasDue, NHibernateUtil.Boolean)
                 .SetParameter("Now", now, NHibernateUtil.DateTime);

        public async Task<PatientDetailDto?> GetDetailAsync(long registryId, DateTime now)
        {
            // 1) The registry with its bill
            const string detailSql = @"
                SELECT  r.Id            AS RegistryId,
                        r.PatientId,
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
                        r.PaidAmount,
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
                        CASE WHEN tb.TotalBill - r.PaidAmount > 0 THEN tb.TotalBill - r.PaidAmount ELSE 0 END AS DueAmount
                FROM    dbo.PatientRegistry r
                        INNER JOIN dbo.Patient p ON p.Id = r.PatientId
                        INNER JOIN dbo.Doctors d ON d.Id = r.DoctorId
                        LEFT JOIN (
                            SELECT  RegistryId, COUNT(*) AS TestCount, SUM(TestAmount) AS TestTotal
                            FROM    dbo.MedicalTests
                            WHERE   RegistryId = :RegistryId
                            GROUP BY RegistryId
                        ) t ON t.RegistryId = r.Id
                        CROSS APPLY (SELECT DATEDIFF(DAY, r.AdmitDate, ISNULL(r.ReleaseDate, :Now)) AS DayDiff) dd
                        CROSS APPLY (SELECT CASE WHEN dd.DayDiff < 1 THEN 1 ELSE dd.DayDiff END AS Days) dy
                        CROSS APPLY (SELECT r.CabinFeePerDay * dy.Days AS CabinTotal) ct
                        CROSS APPLY (SELECT ct.CabinTotal + r.DoctorFee + r.OtherCharges + ISNULL(t.TestTotal, 0) AS TotalBill) tb
                WHERE   r.Id = :RegistryId;";

            // 2) Its medical tests (shown columns only)
            const string testsSql = @"
                SELECT  m.Id, c.TestName, m.TestDate, m.ResultRemarks, m.TestAmount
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
                                    TestCode = $"T{x.Id:D4}",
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
            RegistryCode = $"H{r.RegistryId:D4}",
            PatientCode = $"P{r.PatientId:D4}",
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
            RegistryCode = $"H{r.RegistryId:D4}",
            Status = r.Status,
            StatusText = StatusText(r.Status),

            PatientCode = $"P{r.PatientId:D4}",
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
            public long PatientId { get; set; }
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
        }

        private sealed class TotalsRow
        {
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
            public long PatientId { get; set; }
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
            public string TestName { get; set; } = string.Empty;
            public DateTime TestDate { get; set; }
            public string? ResultRemarks { get; set; }
            public decimal TestAmount { get; set; }
        }
    }
}
