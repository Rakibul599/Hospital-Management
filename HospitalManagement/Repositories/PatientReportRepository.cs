using System.Data;
using HospitalManagement.Data;
using HospitalManagement.Models.Entities;
using Microsoft.Data.SqlClient;

namespace HospitalManagement.Repositories
{
    public interface IPatientReportRepository
    {

        Task<(IEnumerable<PatientReportRow> Rows, PatientReportTotals Totals)> GetReportAsync(
            DateTime? fromDate, DateTime? toDate, int? status, bool? hasDue,
            DateTime now, int admittedStatus, int deceasedStatus);


        Task<(PatientDetailRow? Header, IEnumerable<MedicalTest> Tests)> GetDetailAsync(long registryId, DateTime now);
    }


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

        public async Task<(IEnumerable<PatientReportRow> Rows, PatientReportTotals Totals)> GetReportAsync(
            DateTime? fromDate, DateTime? toDate, int? status, bool? hasDue,
            DateTime now, int admittedStatus, int deceasedStatus)
        {
            // Two result sets in one round trip: 1) the rows, 2) summary + grand total
            const string sql = ReportCte + @"
                SELECT  RegistryId, PatientId, PatientName, Age, Gender, Diagnosis,
                        DoctorName, DoctorSpecialization, CabinNo, AdmitDate, ReleaseDate,
                        Status, CabinFeePerDay, DoctorFee, OtherCharges, PaidAmount,
                        TestCount, TestTotal, TotalBill, DueAmount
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

            var rows = new List<PatientReportRow>();
            var totals = new PatientReportTotals();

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
            while (await reader.ReadAsync())
            {
                rows.Add(MapRow(reader));
            }

            if (await reader.NextResultAsync() && await reader.ReadAsync())
            {
                totals = MapTotals(reader);
            }

            return (rows, totals);
        }

        public async Task<(PatientDetailRow? Header, IEnumerable<MedicalTest> Tests)> GetDetailAsync(long registryId, DateTime now)
        {
            // Two result sets: 1) the registry with its bill, 2) its medical tests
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

                SELECT  m.Id, m.RegistryId, m.TestId, m.TestDate, m.TestAmount, m.ResultRemarks,
                        m.CreationTime, m.ModificationTime, c.TestName
                FROM    dbo.MedicalTests m
                        INNER JOIN dbo.TestCatalog c ON c.Id = m.TestId
                WHERE   m.RegistryId = @RegistryId
                ORDER BY m.TestDate, m.Id;";

            PatientDetailRow? header = null;
            var tests = new List<MedicalTest>();

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add("@RegistryId", SqlDbType.BigInt).Value = registryId;
            command.Parameters.Add("@Now", SqlDbType.DateTime).Value = now;

            await using var reader = await command.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                header = MapDetail(reader);
            }

            if (await reader.NextResultAsync())
            {
                while (await reader.ReadAsync())
                {
                    tests.Add(MapTest(reader));
                }
            }

            return (header, tests);
        }

        private static string? GetNullableString(SqlDataReader reader, string column)
        {
            var ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
        }

        private static DateTime? GetNullableDateTime(SqlDataReader reader, string column)
        {
            var ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);
        }

        private static PatientDetailRow MapDetail(SqlDataReader reader)
        {
            var bloodOrdinal = reader.GetOrdinal("BloodGroup");

            return new PatientDetailRow
            {
                RegistryId = reader.GetInt64(reader.GetOrdinal("RegistryId")),
                PatientId = reader.GetInt64(reader.GetOrdinal("PatientId")),
                PatientName = reader.GetString(reader.GetOrdinal("PatientName")),
                Age = reader.GetInt32(reader.GetOrdinal("Age")),
                Gender = reader.GetInt32(reader.GetOrdinal("Gender")),
                BloodGroup = reader.IsDBNull(bloodOrdinal) ? null : reader.GetInt32(bloodOrdinal),
                Phone = GetNullableString(reader, "Phone"),
                Address = GetNullableString(reader, "Address"),
                EmergencyContract = GetNullableString(reader, "EmergencyContract"),
                Diagnosis = reader.GetString(reader.GetOrdinal("Diagnosis")),
                DoctorName = reader.GetString(reader.GetOrdinal("DoctorName")),
                DoctorSpecialization = GetNullableString(reader, "DoctorSpecialization"),
                CabinNo = reader.GetString(reader.GetOrdinal("CabinNo")),
                CabinFeePerDay = reader.GetDecimal(reader.GetOrdinal("CabinFeePerDay")),
                DoctorFee = reader.GetDecimal(reader.GetOrdinal("DoctorFee")),
                OtherCharges = reader.GetDecimal(reader.GetOrdinal("OtherCharges")),
                PaidAmount = reader.GetDecimal(reader.GetOrdinal("PaidAmount")),
                AdmitDate = reader.GetDateTime(reader.GetOrdinal("AdmitDate")),
                ReleaseDate = GetNullableDateTime(reader, "ReleaseDate"),
                Status = reader.GetInt32(reader.GetOrdinal("Status")),
                DateOfDeath = GetNullableDateTime(reader, "DateOfDeath"),
                ReasonOfDeath = GetNullableString(reader, "ReasonOfDeath"),
                Days = reader.GetInt32(reader.GetOrdinal("Days")),
                TestCount = reader.GetInt32(reader.GetOrdinal("TestCount")),
                TestTotal = reader.GetDecimal(reader.GetOrdinal("TestTotal")),
                CabinTotal = reader.GetDecimal(reader.GetOrdinal("CabinTotal")),
                TotalBill = reader.GetDecimal(reader.GetOrdinal("TotalBill")),
                DueAmount = reader.GetDecimal(reader.GetOrdinal("DueAmount"))
            };
        }

        private static MedicalTest MapTest(SqlDataReader reader) => new()
        {
            Id = reader.GetInt64(reader.GetOrdinal("Id")),
            RegistryId = reader.GetInt64(reader.GetOrdinal("RegistryId")),
            TestId = reader.GetInt32(reader.GetOrdinal("TestId")),
            TestDate = reader.GetDateTime(reader.GetOrdinal("TestDate")),
            TestAmount = reader.GetDecimal(reader.GetOrdinal("TestAmount")),
            ResultRemarks = GetNullableString(reader, "ResultRemarks"),
            CreationTime = reader.GetDateTime(reader.GetOrdinal("CreationTime")),
            ModificationTime = GetNullableDateTime(reader, "ModificationTime"),
            TestName = reader.GetString(reader.GetOrdinal("TestName"))
        };

        private static PatientReportRow MapRow(SqlDataReader reader)
        {
            var specOrdinal = reader.GetOrdinal("DoctorSpecialization");
            var releaseOrdinal = reader.GetOrdinal("ReleaseDate");

            return new PatientReportRow
            {
                RegistryId = reader.GetInt64(reader.GetOrdinal("RegistryId")),
                PatientId = reader.GetInt64(reader.GetOrdinal("PatientId")),
                PatientName = reader.GetString(reader.GetOrdinal("PatientName")),
                Age = reader.GetInt32(reader.GetOrdinal("Age")),
                Gender = reader.GetInt32(reader.GetOrdinal("Gender")),
                Diagnosis = reader.GetString(reader.GetOrdinal("Diagnosis")),
                DoctorName = reader.GetString(reader.GetOrdinal("DoctorName")),
                DoctorSpecialization = reader.IsDBNull(specOrdinal) ? null : reader.GetString(specOrdinal),
                CabinNo = reader.GetString(reader.GetOrdinal("CabinNo")),
                AdmitDate = reader.GetDateTime(reader.GetOrdinal("AdmitDate")),
                ReleaseDate = reader.IsDBNull(releaseOrdinal) ? null : reader.GetDateTime(releaseOrdinal),
                Status = reader.GetInt32(reader.GetOrdinal("Status")),
                CabinFeePerDay = reader.GetDecimal(reader.GetOrdinal("CabinFeePerDay")),
                DoctorFee = reader.GetDecimal(reader.GetOrdinal("DoctorFee")),
                OtherCharges = reader.GetDecimal(reader.GetOrdinal("OtherCharges")),
                PaidAmount = reader.GetDecimal(reader.GetOrdinal("PaidAmount")),
                TestCount = reader.GetInt32(reader.GetOrdinal("TestCount")),
                TestTotal = reader.GetDecimal(reader.GetOrdinal("TestTotal")),
                TotalBill = reader.GetDecimal(reader.GetOrdinal("TotalBill")),
                DueAmount = reader.GetDecimal(reader.GetOrdinal("DueAmount"))
            };
        }

        private static PatientReportTotals MapTotals(SqlDataReader reader) => new()
        {
            Records = reader.GetInt32(reader.GetOrdinal("Records")),
            TotalPatients = reader.GetInt32(reader.GetOrdinal("TotalPatients")),
            CurrentlyAdmitted = reader.GetInt32(reader.GetOrdinal("CurrentlyAdmitted")),
            Deceased = reader.GetInt32(reader.GetOrdinal("Deceased")),
            Tests = reader.GetInt32(reader.GetOrdinal("Tests")),
            TestTotal = reader.GetDecimal(reader.GetOrdinal("TestTotal")),
            TotalBill = reader.GetDecimal(reader.GetOrdinal("TotalBill")),
            Paid = reader.GetDecimal(reader.GetOrdinal("Paid")),
            Due = reader.GetDecimal(reader.GetOrdinal("Due"))
        };
    }
}
