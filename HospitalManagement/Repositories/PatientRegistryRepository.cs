using System.Data;
using HospitalManagement.Data;
using HospitalManagement.Models.DTOs;
using HospitalManagement.Models.Entities;
using HospitalManagement.Services;
using Microsoft.Data.SqlClient;

namespace HospitalManagement.Repositories
{
    public interface IPatientRegistryRepository
    {
        Task<IEnumerable<PatientRegistry>> GetAllAsync();
        Task<IEnumerable<RegistryDropdownDto>> GetDropdownByStatusAsync(int status);
        Task<PatientRegistry?> GetByIdAsync(long id);
        Task<long> InsertAsync(PatientRegistry registry);
        Task<bool> PatientHasStatusAsync(long patientId, int status);
        Task<bool> CabinHasStatusAsync(string cabinNo, int status);
        Task<bool> ReleaseAsync(long id, DateTime releaseDate, int newStatus, decimal payment,
            DateTime? dateOfDeath, string? reasonOfDeath, int expectedStatus);
    }

    /// <summary>
    /// PatientRegistry data access using raw, parameterized SQL (ADO.NET).
    /// </summary>
    public class PatientRegistryRepository : IPatientRegistryRepository
    {
        // Registry columns + patient and doctor names via JOIN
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

        private readonly IDbConnectionFactory _connectionFactory;

        public PatientRegistryRepository(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        // Rows are read with LINQ (no loop written here). ToList() reads every row
        // before the reader/connection are closed. LINQ reads rows synchronously.
        public async Task<IEnumerable<PatientRegistry>> GetAllAsync()
        {
            var sql = SelectWithJoins + " ORDER BY r.Id;";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);
            await using var reader = await command.ExecuteReaderAsync();

            return reader.Cast<IDataRecord>().Select(Map).ToList();
        }

        /// <summary>
        /// Medical Tests registry dropdown: only the 4 columns it shows (code is built from Id).
        /// </summary>
        public async Task<IEnumerable<RegistryDropdownDto>> GetDropdownByStatusAsync(int status)
        {
            const string sql = @"
                SELECT  r.Id, p.FullName, r.AdmitDate, r.Diagnosis
                FROM    dbo.PatientRegistry r
                        INNER JOIN dbo.Patient p ON p.Id = r.PatientId
                WHERE   r.Status = @Status
                ORDER BY r.Id;";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@Status", SqlDbType.Int).Value = status;

            await using var reader = await command.ExecuteReaderAsync();
            return reader.Cast<IDataRecord>()
                         .Select(r =>
                         {
                             var id = r.GetInt64(0);
                             return new RegistryDropdownDto
                             {
                                 Id = id,
                                 RegistryCode = $"H{id:D4}",
                                 PatientName = r.GetString(1),
                                 AdmitDate = DateDisplay.Format(r.GetDateTime(2)),
                                 Diagnosis = r.GetString(3)
                             };
                         })
                         .ToList();
        }

        public async Task<PatientRegistry?> GetByIdAsync(long id)
        {
            var sql = SelectWithJoins + " WHERE r.Id = @Id;";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@Id", SqlDbType.BigInt).Value = id;

            await using var reader = await command.ExecuteReaderAsync();
            return await reader.ReadAsync() ? Map(reader) : null;
        }

        public async Task<long> InsertAsync(PatientRegistry registry)
        {
            const string sql = @"
                INSERT INTO dbo.PatientRegistry
                    (PatientId, DoctorId, AdmitDate, Diagnosis, CabinNo, CabinFeePerDay,
                     DoctorFee, OtherCharges, PaidAmount, ReleaseDate, Status, CreationTime, ModificationTime)
                VALUES
                    (@PatientId, @DoctorId, @AdmitDate, @Diagnosis, @CabinNo, @CabinFeePerDay,
                     @DoctorFee, @OtherCharges, @PaidAmount, NULL, @Status, GETDATE(), GETDATE());

                SELECT CAST(SCOPE_IDENTITY() AS BIGINT);";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add("@PatientId", SqlDbType.BigInt).Value = registry.PatientId;
            command.Parameters.Add("@DoctorId", SqlDbType.Int).Value = registry.DoctorId;
            command.Parameters.Add("@AdmitDate", SqlDbType.DateTime).Value = registry.AdmitDate;
            command.Parameters.Add("@Diagnosis", SqlDbType.VarChar, 200).Value = registry.Diagnosis;
            command.Parameters.Add("@CabinNo", SqlDbType.VarChar, 50).Value = registry.CabinNo;
            AddMoney(command, "@CabinFeePerDay", registry.CabinFeePerDay);
            AddMoney(command, "@DoctorFee", registry.DoctorFee);
            AddMoney(command, "@OtherCharges", registry.OtherCharges);
            AddMoney(command, "@PaidAmount", registry.PaidAmount);
            command.Parameters.Add("@Status", SqlDbType.Int).Value = registry.Status;

            var newId = await command.ExecuteScalarAsync();
            return Convert.ToInt64(newId);
        }

        public async Task<bool> PatientHasStatusAsync(long patientId, int status)
        {
            const string sql = @"
                SELECT CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.PatientRegistry WHERE PatientId = @PatientId AND Status = @Status
                ) THEN 1 ELSE 0 END;";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@PatientId", SqlDbType.BigInt).Value = patientId;
            command.Parameters.Add("@Status", SqlDbType.Int).Value = status;

            return Convert.ToInt32(await command.ExecuteScalarAsync()) == 1;
        }

        public async Task<bool> CabinHasStatusAsync(string cabinNo, int status)
        {
            const string sql = @"
                SELECT CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.PatientRegistry WHERE CabinNo = @CabinNo AND Status = @Status
                ) THEN 1 ELSE 0 END;";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@CabinNo", SqlDbType.VarChar, 50).Value = cabinNo;
            command.Parameters.Add("@Status", SqlDbType.Int).Value = status;

            return Convert.ToInt32(await command.ExecuteScalarAsync()) == 1;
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
                SET    ReleaseDate      = @ReleaseDate,
                       Status           = @NewStatus,
                       PaidAmount       = PaidAmount + @Payment,
                       DateOfDeath      = @DateOfDeath,
                       ReasonOfDeath    = @ReasonOfDeath,
                       ModificationTime = GETDATE()
                WHERE  Id = @Id AND Status = @ExpectedStatus;";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add("@Id", SqlDbType.BigInt).Value = id;
            command.Parameters.Add("@ReleaseDate", SqlDbType.DateTime).Value = releaseDate;
            command.Parameters.Add("@NewStatus", SqlDbType.Int).Value = newStatus;
            AddMoney(command, "@Payment", payment);
            command.Parameters.Add("@DateOfDeath", SqlDbType.Date).Value = (object?)dateOfDeath ?? DBNull.Value;
            command.Parameters.Add("@ReasonOfDeath", SqlDbType.VarChar, 200).Value = (object?)reasonOfDeath ?? DBNull.Value;
            command.Parameters.Add("@ExpectedStatus", SqlDbType.Int).Value = expectedStatus;

            return await command.ExecuteNonQueryAsync() == 1;
        }

        private static void AddMoney(SqlCommand command, string name, decimal value)
        {
            var p = command.Parameters.Add(name, SqlDbType.Decimal);
            p.Precision = 10;
            p.Scale = 2;
            p.Value = value;
        }

        private static PatientRegistry Map(IDataRecord reader)
        {
            var releaseOrdinal = reader.GetOrdinal("ReleaseDate");
            var specOrdinal = reader.GetOrdinal("DoctorSpecialization");

            return new PatientRegistry
            {
                Id = reader.GetInt64(reader.GetOrdinal("Id")),
                PatientId = reader.GetInt64(reader.GetOrdinal("PatientId")),
                DoctorId = reader.GetInt32(reader.GetOrdinal("DoctorId")),
                AdmitDate = reader.GetDateTime(reader.GetOrdinal("AdmitDate")),
                Diagnosis = reader.GetString(reader.GetOrdinal("Diagnosis")),
                CabinNo = reader.GetString(reader.GetOrdinal("CabinNo")),
                CabinFeePerDay = reader.GetDecimal(reader.GetOrdinal("CabinFeePerDay")),
                DoctorFee = reader.GetDecimal(reader.GetOrdinal("DoctorFee")),
                OtherCharges = reader.GetDecimal(reader.GetOrdinal("OtherCharges")),
                PaidAmount = reader.GetDecimal(reader.GetOrdinal("PaidAmount")),
                ReleaseDate = reader.IsDBNull(releaseOrdinal) ? null : reader.GetDateTime(releaseOrdinal),
                DateOfDeath = reader.IsDBNull(reader.GetOrdinal("DateOfDeath")) ? null : reader.GetDateTime(reader.GetOrdinal("DateOfDeath")),
                ReasonOfDeath = reader.IsDBNull(reader.GetOrdinal("ReasonOfDeath")) ? null : reader.GetString(reader.GetOrdinal("ReasonOfDeath")),
                Status = reader.GetInt32(reader.GetOrdinal("Status")),
                CreationTime = reader.GetDateTime(reader.GetOrdinal("CreationTime")),
                ModificationTime = reader.GetDateTime(reader.GetOrdinal("ModificationTime")),
                PatientName = reader.GetString(reader.GetOrdinal("PatientName")),
                PatientAge = reader.GetInt32(reader.GetOrdinal("PatientAge")),
                TestsTotal = reader.GetDecimal(reader.GetOrdinal("TestsTotal")),
                DoctorName = reader.GetString(reader.GetOrdinal("DoctorName")),
                DoctorSpecialization = reader.IsDBNull(specOrdinal) ? null : reader.GetString(specOrdinal)
            };
        }
    }
}
