using System.Data;
using HospitalManagement.Data;
using HospitalManagement.Models.Entities;
using Microsoft.Data.SqlClient;

namespace HospitalManagement.Repositories
{
    public interface IMedicalTestRepository
    {
        Task<IEnumerable<MedicalTest>> GetAllAsync();
        Task<MedicalTest?> GetByIdAsync(long id);
        Task<long> InsertAsync(MedicalTest test);
    }

    /// <summary>
    /// MedicalTests data access using raw, parameterized SQL (ADO.NET).
    /// </summary>
    public class MedicalTestRepository : IMedicalTestRepository
    {
        // Test columns + patient name and test name via JOIN
        private const string SelectWithJoins = @"
            SELECT  m.Id, m.RegistryId, m.TestId, m.TestDate, m.TestAmount, m.ResultRemarks,
                    m.CreationTime, m.ModificationTime,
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

        public async Task<IEnumerable<MedicalTest>> GetAllAsync()
        {
            var sql = SelectWithJoins + " ORDER BY m.Id;";

            var list = new List<MedicalTest>();

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);
            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                list.Add(Map(reader));
            }

            return list;
        }

        public async Task<MedicalTest?> GetByIdAsync(long id)
        {
            var sql = SelectWithJoins + " WHERE m.Id = @Id;";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@Id", SqlDbType.BigInt).Value = id;

            await using var reader = await command.ExecuteReaderAsync();
            return await reader.ReadAsync() ? Map(reader) : null;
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

        private static MedicalTest Map(SqlDataReader reader)
        {
            var remarksOrdinal = reader.GetOrdinal("ResultRemarks");
            var modOrdinal = reader.GetOrdinal("ModificationTime");

            return new MedicalTest
            {
                Id = reader.GetInt64(reader.GetOrdinal("Id")),
                RegistryId = reader.GetInt64(reader.GetOrdinal("RegistryId")),
                TestId = reader.GetInt32(reader.GetOrdinal("TestId")),
                TestDate = reader.GetDateTime(reader.GetOrdinal("TestDate")),
                TestAmount = reader.GetDecimal(reader.GetOrdinal("TestAmount")),
                ResultRemarks = reader.IsDBNull(remarksOrdinal) ? null : reader.GetString(remarksOrdinal),
                CreationTime = reader.GetDateTime(reader.GetOrdinal("CreationTime")),
                ModificationTime = reader.IsDBNull(modOrdinal) ? null : reader.GetDateTime(modOrdinal),
                PatientName = reader.GetString(reader.GetOrdinal("PatientName")),
                TestName = reader.GetString(reader.GetOrdinal("TestName"))
            };
        }
    }
}
