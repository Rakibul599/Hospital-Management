using System.Data;
using HospitalManagement.Data;
using HospitalManagement.Models.Entities;
using Microsoft.Data.SqlClient;

namespace HospitalManagement.Repositories
{
    public interface IPatientRepository
    {
        Task<IEnumerable<Patient>> GetAllAsync();
        Task<Patient?> GetByIdAsync(long id);
        Task<long> InsertAsync(Patient patient);
    }
    public class PatientRepository : IPatientRepository
    {
        private const string SelectColumns = @"
            Id, FullName, Age, Gender, BloodGroup, Phone, Address,
            EmergencyContract, CreationTime, ModificationTime";

        private readonly IDbConnectionFactory _connectionFactory;

        public PatientRepository(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public async Task<IEnumerable<Patient>> GetAllAsync()
        {
            var sql = $"SELECT {SelectColumns} FROM dbo.Patient ORDER BY Id;";

            var patients = new List<Patient>();

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);
            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                patients.Add(Map(reader));
            }

            return patients;
        }

        public async Task<Patient?> GetByIdAsync(long id)
        {
            var sql = $"SELECT {SelectColumns} FROM dbo.Patient WHERE Id = @Id;";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@Id", SqlDbType.BigInt).Value = id;

            await using var reader = await command.ExecuteReaderAsync();
            return await reader.ReadAsync() ? Map(reader) : null;
        }

        public async Task<long> InsertAsync(Patient patient)
        {
            const string sql = @"
                INSERT INTO dbo.Patient
                    (FullName, Age, Gender, BloodGroup, Phone, Address, EmergencyContract, CreationTime, ModificationTime)
                VALUES
                    (@FullName, @Age, @Gender, @BloodGroup, @Phone, @Address, @EmergencyContract, GETDATE(), GETDATE());

                SELECT CAST(SCOPE_IDENTITY() AS BIGINT);";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add("@FullName", SqlDbType.NVarChar, 60).Value = patient.FullName;
            command.Parameters.Add("@Age", SqlDbType.Int).Value = patient.Age;
            command.Parameters.Add("@Gender", SqlDbType.Int).Value = patient.Gender;
            command.Parameters.Add("@BloodGroup", SqlDbType.Int).Value = (object?)patient.BloodGroup ?? DBNull.Value;
            command.Parameters.Add("@Phone", SqlDbType.VarChar, 20).Value = (object?)patient.Phone ?? DBNull.Value;
            command.Parameters.Add("@Address", SqlDbType.VarChar, 150).Value = (object?)patient.Address ?? DBNull.Value;
            command.Parameters.Add("@EmergencyContract", SqlDbType.VarChar, 20).Value = (object?)patient.EmergencyContract ?? DBNull.Value;

            var newId = await command.ExecuteScalarAsync();
            return Convert.ToInt64(newId);
        }

        private static Patient Map(SqlDataReader reader) => new()
        {
            Id = reader.GetInt64(reader.GetOrdinal("Id")),
            FullName = reader.GetString(reader.GetOrdinal("FullName")),
            Age = reader.GetInt32(reader.GetOrdinal("Age")),
            Gender = reader.GetInt32(reader.GetOrdinal("Gender")),
            BloodGroup = GetNullableInt(reader, "BloodGroup"),
            Phone = GetNullableString(reader, "Phone"),
            Address = GetNullableString(reader, "Address"),
            EmergencyContract = GetNullableString(reader, "EmergencyContract"),
            CreationTime = reader.GetDateTime(reader.GetOrdinal("CreationTime")),
            ModificationTime = reader.GetDateTime(reader.GetOrdinal("ModificationTime"))
        };

        private static int? GetNullableInt(SqlDataReader reader, string column)
        {
            var ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? null : reader.GetInt32(ordinal);
        }

        private static string? GetNullableString(SqlDataReader reader, string column)
        {
            var ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
        }
    }
}
