using System.Data;
using HospitalManagement.Data;
using HospitalManagement.Models.DTOs;
using HospitalManagement.Models.Entities;
using HospitalManagement.Services;
using Microsoft.Data.SqlClient;

namespace HospitalManagement.Repositories
{
    public interface IMedicalTestRepository
    {
        Task<IEnumerable<MedicalTestDto>> GetAllAsync();
        Task<MedicalTestDto?> GetByIdAsync(long id);
        Task<long> InsertAsync(MedicalTest test);
    }

    /// <summary>
    /// MedicalTests data access using raw, parameterized SQL (ADO.NET).
    /// </summary>
    public class MedicalTestRepository : IMedicalTestRepository
    {
        // Only the columns the Medical Test Records table shows + patient and test names via JOIN
        private const string SelectWithJoins = @"
            SELECT  m.Id, m.RegistryId, m.TestId, m.TestDate, m.TestAmount, m.ResultRemarks,
                    p.FullName AS PatientName,
                    c.TestName AS TestName
            FROM    dbo.MedicalTests m
                    INNER JOIN dbo.PatientRegistry r ON r.Id = m.RegistryId
                    INNER JOIN dbo.Patient         p ON p.Id = r.PatientId
                    INNER JOIN dbo.TestCatalog     c ON c.Id = m.TestId";

        private readonly IDbConnectionFactory _connectionFactory;

        public MedicalTestRepository(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        // Rows are read with LINQ (no loop written here). ToList() reads every row
        // before the reader/connection are closed. LINQ reads rows synchronously.
        public async Task<IEnumerable<MedicalTestDto>> GetAllAsync()
        {
            var sql = SelectWithJoins + " ORDER BY m.Id;";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);
            await using var reader = await command.ExecuteReaderAsync();

            return reader.Cast<IDataRecord>().Select(MapToDto).ToList();
        }

        public async Task<MedicalTestDto?> GetByIdAsync(long id)
        {
            var sql = SelectWithJoins + " WHERE m.Id = @Id;";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@Id", SqlDbType.BigInt).Value = id;

            await using var reader = await command.ExecuteReaderAsync();
            return await reader.ReadAsync() ? MapToDto(reader) : null;
        }

        public async Task<long> InsertAsync(MedicalTest test)
        {
            const string sql = @"
                INSERT INTO dbo.MedicalTests
                    (RegistryId, TestId, TestDate, TestAmount, ResultRemarks, CreationTime)
                VALUES
                    (@RegistryId, @TestId, @TestDate, @TestAmount, @ResultRemarks, GETDATE());

                SELECT CAST(SCOPE_IDENTITY() AS BIGINT);";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add("@RegistryId", SqlDbType.BigInt).Value = test.RegistryId;
            command.Parameters.Add("@TestId", SqlDbType.Int).Value = test.TestId;
            command.Parameters.Add("@TestDate", SqlDbType.Date).Value = test.TestDate.Date;

            var amount = command.Parameters.Add("@TestAmount", SqlDbType.Decimal);
            amount.Precision = 10;
            amount.Scale = 2;
            amount.Value = test.TestAmount;

            command.Parameters.Add("@ResultRemarks", SqlDbType.NVarChar, 250).Value =
                (object?)test.ResultRemarks ?? DBNull.Value;

            var newId = await command.ExecuteScalarAsync();
            return Convert.ToInt64(newId);
        }

        // Row → MedicalTestDto (display values: T0001, H0001, "20 Dec 2026")
        private static MedicalTestDto MapToDto(IDataRecord reader)
        {
            var id = reader.GetInt64(reader.GetOrdinal("Id"));
            var registryId = reader.GetInt64(reader.GetOrdinal("RegistryId"));
            var remarksOrdinal = reader.GetOrdinal("ResultRemarks");

            return new MedicalTestDto
            {
                Id = id,
                TestCode = $"T{id:D4}",
                RegistryId = registryId,
                RegistryCode = $"H{registryId:D4}",
                PatientName = reader.GetString(reader.GetOrdinal("PatientName")),
                TestId = reader.GetInt32(reader.GetOrdinal("TestId")),
                TestName = reader.GetString(reader.GetOrdinal("TestName")),
                TestDate = DateDisplay.Format(reader.GetDateTime(reader.GetOrdinal("TestDate")).Date),
                TestAmount = reader.GetDecimal(reader.GetOrdinal("TestAmount")),
                ResultRemarks = reader.IsDBNull(remarksOrdinal) ? null : reader.GetString(remarksOrdinal)
            };
        }
    }
}
