using System.Data;
using HospitalManagement.Data;
using HospitalManagement.Models.DTOs;
using HospitalManagement.Models.Enums;
using HospitalManagement.Services;
using Microsoft.Data.SqlClient;

namespace HospitalManagement.Repositories
{
    public interface IPatientReportRepository
    {
        /// <summary>Report rows + summary cards + grand total. Bill and totals are calculated in SQL.</summary>
        Task<PatientReportDto> GetReportAsync(
            DateTime? fromDate, DateTime? toDate, int? status, bool? hasDue,
            DateTime now, int admittedStatus, int deceasedStatus);

        /// <summary>Full report of one registry (Details page), or null if it does not exist.</summary>
        Task<PatientDetailDto?> GetDetailAsync(long registryId, DateTime now);
    }

    /// <summary>
    /// Patient Report data access using raw, parameterized SQL (ADO.NET).
    /// Rows are read straight into DTOs with LINQ (no loop written here);
    /// ToList() reads every row before the reader is closed.
    /// </summary>
    public class PatientReportRepository : IPatientReportRepository
    {
        // Filtered admissions with their bill. Used by both statements below.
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
                            DATEDIFF(DAY, r.AdmitDate, ISNULL(r.ReleaseDate, @Now)) AS DayDiff
                    FROM    dbo.PatientRegistry r
                            INNER JOIN dbo.Patient p ON p.Id = r.PatientId
                            INNER JOIN dbo.Doctors d ON d.Id = r.DoctorId
                            LEFT JOIN (
                                SELECT  RegistryId, COUNT(*) AS TestCount, SUM(TestAmount) AS TestTotal
                                FROM    dbo.MedicalTests
                                GROUP BY RegistryId
                            ) t ON t.RegistryId = r.Id
                    WHERE   (@FromDate IS NULL OR r.AdmitDate >= @FromDate)
                      AND   (@ToDate   IS NULL OR r.AdmitDate <  DATEADD(DAY, 1, @ToDate))
                      AND   (@Status   IS NULL OR r.Status = @Status)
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
                WHERE   (@HasDue IS NULL
                         OR (@HasDue = 1 AND DueAmount > 0)
                         OR (@HasDue = 0 AND DueAmount = 0))";

        private readonly IDbConnectionFactory _connectionFactory;

        public PatientReportRepository(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public async Task<PatientReportDto> GetReportAsync(
            DateTime? fromDate, DateTime? toDate, int? status, bool? hasDue,
            DateTime now, int admittedStatus, int deceasedStatus)
        {
            // Two result sets in one round trip: 1) the rows (only the columns the table shows),
            // 2) summary cards + grand total
            const string sql = ReportCte + @"
                SELECT  RegistryId, PatientId, PatientName, Age, Gender, Diagnosis,
                        DoctorName, DoctorSpecialization, CabinNo, AdmitDate, ReleaseDate,
                        Status, TestCount, TestTotal, TotalBill, PaidAmount, DueAmount
                FROM    Report" + PaymentWhere + @"
                ORDER BY RegistryId;
" + ReportCte + @"
                SELECT  COUNT(*)                                                    AS Records,
                        COUNT(DISTINCT PatientId)                                   AS TotalPatients,
                        ISNULL(SUM(CASE WHEN Status = @AdmittedStatus THEN 1 ELSE 0 END), 0) AS CurrentlyAdmitted,
                        ISNULL(SUM(CASE WHEN Status = @DeceasedStatus THEN 1 ELSE 0 END), 0) AS Deceased,
                        ISNULL(SUM(TestCount), 0)                                   AS Tests,
                        ISNULL(SUM(TestTotal), 0)                                   AS TestTotal,
                        ISNULL(SUM(TotalBill), 0)                                   AS TotalBill,
                        ISNULL(SUM(PaidAmount), 0)                                  AS Paid,
                        ISNULL(SUM(DueAmount), 0)                                   AS Due
                FROM    Report" + PaymentWhere + ";";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add("@FromDate", SqlDbType.Date).Value = (object?)fromDate?.Date ?? DBNull.Value;
            command.Parameters.Add("@ToDate", SqlDbType.Date).Value = (object?)toDate?.Date ?? DBNull.Value;
            command.Parameters.Add("@Status", SqlDbType.Int).Value = (object?)status ?? DBNull.Value;
            command.Parameters.Add("@HasDue", SqlDbType.Bit).Value = (object?)hasDue ?? DBNull.Value;
            command.Parameters.Add("@Now", SqlDbType.DateTime).Value = now;
            command.Parameters.Add("@AdmittedStatus", SqlDbType.Int).Value = admittedStatus;
            command.Parameters.Add("@DeceasedStatus", SqlDbType.Int).Value = deceasedStatus;

            await using var reader = await command.ExecuteReaderAsync();

            var report = new PatientReportDto
            {
                Rows = reader.Cast<IDataRecord>().Select(MapRow).ToList()
            };

            if (await reader.NextResultAsync() && await reader.ReadAsync())
            {
                report.Summary = new PatientReportSummaryDto
                {
                    TotalPatients = reader.GetInt32(reader.GetOrdinal("TotalPatients")),
                    CurrentlyAdmitted = reader.GetInt32(reader.GetOrdinal("CurrentlyAdmitted")),
                    Deceased = reader.GetInt32(reader.GetOrdinal("Deceased")),
                    TotalBilled = reader.GetDecimal(reader.GetOrdinal("TotalBill")),
                    TotalPaid = reader.GetDecimal(reader.GetOrdinal("Paid")),
                    TotalDue = reader.GetDecimal(reader.GetOrdinal("Due"))
                };

                report.GrandTotal = new PatientReportTotalDto
                {
                    Records = reader.GetInt32(reader.GetOrdinal("Records")),
                    Tests = reader.GetInt32(reader.GetOrdinal("Tests")),
                    TestTotal = reader.GetDecimal(reader.GetOrdinal("TestTotal")),
                    TotalBill = reader.GetDecimal(reader.GetOrdinal("TotalBill")),
                    Paid = reader.GetDecimal(reader.GetOrdinal("Paid")),
                    Due = reader.GetDecimal(reader.GetOrdinal("Due"))
                };
            }

            return report;
        }

        public async Task<PatientDetailDto?> GetDetailAsync(long registryId, DateTime now)
        {
            // Two result sets: 1) the registry with its bill, 2) its medical tests (shown columns only)
            const string sql = @"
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
                            WHERE   RegistryId = @RegistryId
                            GROUP BY RegistryId
                        ) t ON t.RegistryId = r.Id
                        CROSS APPLY (SELECT DATEDIFF(DAY, r.AdmitDate, ISNULL(r.ReleaseDate, @Now)) AS DayDiff) dd
                        CROSS APPLY (SELECT CASE WHEN dd.DayDiff < 1 THEN 1 ELSE dd.DayDiff END AS Days) dy
                        CROSS APPLY (SELECT r.CabinFeePerDay * dy.Days AS CabinTotal) ct
                        CROSS APPLY (SELECT ct.CabinTotal + r.DoctorFee + r.OtherCharges + ISNULL(t.TestTotal, 0) AS TotalBill) tb
                WHERE   r.Id = @RegistryId;

                SELECT  m.Id, c.TestName, m.TestDate, m.ResultRemarks, m.TestAmount
                FROM    dbo.MedicalTests m
                        INNER JOIN dbo.TestCatalog c ON c.Id = m.TestId
                WHERE   m.RegistryId = @RegistryId
                ORDER BY m.TestDate, m.Id;";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add("@RegistryId", SqlDbType.BigInt).Value = registryId;
            command.Parameters.Add("@Now", SqlDbType.DateTime).Value = now;

            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
                return null;

            var detail = MapDetail(reader);

            if (await reader.NextResultAsync())
            {
                detail.Tests = reader.Cast<IDataRecord>()
                                     .Select(r => new PatientDetailTestDto
                                     {
                                         TestCode = $"T{r.GetInt64(0):D4}",
                                         TestName = r.GetString(1),
                                         TestDate = DateDisplay.Format(r.GetDateTime(2)),
                                         ResultRemarks = r.IsDBNull(3) ? null : r.GetString(3),
                                         TestAmount = r.GetDecimal(4)
                                     })
                                     .ToList();
            }

            return detail;
        }

        // ---------------------------------------------------------------
        // Mapping: row → DTO (display values: H0001, P0001, "Male", "B+", "20 Dec 2026")
        // ---------------------------------------------------------------
        private static PatientReportRowDto MapRow(IDataRecord reader)
        {
            var registryId = reader.GetInt64(reader.GetOrdinal("RegistryId"));
            var status = reader.GetInt32(reader.GetOrdinal("Status"));

            return new PatientReportRowDto
            {
                RegistryId = registryId,
                RegistryCode = $"H{registryId:D4}",
                PatientCode = $"P{reader.GetInt64(reader.GetOrdinal("PatientId")):D4}",
                PatientName = reader.GetString(reader.GetOrdinal("PatientName")),
                Age = reader.GetInt32(reader.GetOrdinal("Age")),
                Gender = GenderText(reader.GetInt32(reader.GetOrdinal("Gender"))),
                Diagnosis = reader.GetString(reader.GetOrdinal("Diagnosis")),
                DoctorDisplay = DoctorDisplay(reader),
                CabinNo = reader.GetString(reader.GetOrdinal("CabinNo")),
                AdmitDate = DateDisplay.Format(reader.GetDateTime(reader.GetOrdinal("AdmitDate"))),
                ReleaseDate = FormatNullableDate(reader, "ReleaseDate"),
                Status = status,
                StatusText = StatusText(status),
                TestCount = reader.GetInt32(reader.GetOrdinal("TestCount")),
                TestTotal = reader.GetDecimal(reader.GetOrdinal("TestTotal")),
                TotalBill = reader.GetDecimal(reader.GetOrdinal("TotalBill")),
                PaidAmount = reader.GetDecimal(reader.GetOrdinal("PaidAmount")),
                DueAmount = reader.GetDecimal(reader.GetOrdinal("DueAmount"))
            };
        }

        private static PatientDetailDto MapDetail(IDataRecord reader)
        {
            var registryId = reader.GetInt64(reader.GetOrdinal("RegistryId"));
            var status = reader.GetInt32(reader.GetOrdinal("Status"));
            var bloodGroup = GetNullableInt(reader, "BloodGroup");
            var deathOrdinal = reader.GetOrdinal("DateOfDeath");

            return new PatientDetailDto
            {
                RegistryId = registryId,
                RegistryCode = $"H{registryId:D4}",
                Status = status,
                StatusText = StatusText(status),

                PatientCode = $"P{reader.GetInt64(reader.GetOrdinal("PatientId")):D4}",
                PatientName = reader.GetString(reader.GetOrdinal("PatientName")),
                Age = reader.GetInt32(reader.GetOrdinal("Age")),
                Gender = GenderText(reader.GetInt32(reader.GetOrdinal("Gender"))),
                BloodGroup = bloodGroup is int bg && Enum.IsDefined(typeof(BloodGroup), bg)
                    ? ((BloodGroup)bg).ToDisplay()
                    : null,
                Phone = GetNullableString(reader, "Phone"),
                Address = GetNullableString(reader, "Address"),
                EmergencyContract = GetNullableString(reader, "EmergencyContract"),

                Diagnosis = reader.GetString(reader.GetOrdinal("Diagnosis")),
                DoctorDisplay = DoctorDisplay(reader),
                CabinNo = reader.GetString(reader.GetOrdinal("CabinNo")),
                CabinFeePerDay = reader.GetDecimal(reader.GetOrdinal("CabinFeePerDay")),
                AdmitDate = DateDisplay.Format(reader.GetDateTime(reader.GetOrdinal("AdmitDate"))),
                ReleaseDate = FormatNullableDate(reader, "ReleaseDate"),
                Days = reader.GetInt32(reader.GetOrdinal("Days")),
                DateOfDeath = reader.IsDBNull(deathOrdinal) ? null : DateDisplay.Format(reader.GetDateTime(deathOrdinal).Date),
                ReasonOfDeath = GetNullableString(reader, "ReasonOfDeath"),

                TestCount = reader.GetInt32(reader.GetOrdinal("TestCount")),
                TestTotal = reader.GetDecimal(reader.GetOrdinal("TestTotal")),

                CabinTotal = reader.GetDecimal(reader.GetOrdinal("CabinTotal")),
                DoctorFee = reader.GetDecimal(reader.GetOrdinal("DoctorFee")),
                OtherCharges = reader.GetDecimal(reader.GetOrdinal("OtherCharges")),
                TotalBill = reader.GetDecimal(reader.GetOrdinal("TotalBill")),
                PaidAmount = reader.GetDecimal(reader.GetOrdinal("PaidAmount")),
                DueAmount = reader.GetDecimal(reader.GetOrdinal("DueAmount"))
            };
        }

        // "Dr. M. Rahman (Cardiology)", or just the name when there is no specialization
        private static string DoctorDisplay(IDataRecord reader)
        {
            var name = reader.GetString(reader.GetOrdinal("DoctorName"));
            var spec = GetNullableString(reader, "DoctorSpecialization");
            return string.IsNullOrWhiteSpace(spec) ? name : $"{name} ({spec})";
        }

        private static string GenderText(int gender) =>
            Enum.IsDefined(typeof(Gender), gender) ? ((Gender)gender).ToString() : string.Empty;

        private static string StatusText(int status) =>
            Enum.IsDefined(typeof(RegistryStatus), status) ? ((RegistryStatus)status).ToString() : "Unknown";

        private static string? FormatNullableDate(IDataRecord reader, string column)
        {
            var ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? null : DateDisplay.Format(reader.GetDateTime(ordinal));
        }

        private static int? GetNullableInt(IDataRecord reader, string column)
        {
            var ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? null : reader.GetInt32(ordinal);
        }

        private static string? GetNullableString(IDataRecord reader, string column)
        {
            var ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
        }
    }
}
