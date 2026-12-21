using System.Data;
using HospitalManagement.Data;
using HospitalManagement.Models.DTOs;
using HospitalManagement.Models.Entities;
using HospitalManagement.Models.Enums;
using Microsoft.Data.SqlClient;

namespace HospitalManagement.Repositories
{
    public interface IPatientRepository
    {
        Task<IEnumerable<PatientDropdownDto>> GetDropdownAsync();
        Task<PagedResult<PatientDto>> GetPagedAsync(int page, int pageSize, string? search);
        Task<Patient?> GetByIdAsync(long id);
        Task InsertAsync(Patient patient);
    }
    public class PatientRepository : IPatientRepository
    {
        //private const string SelectColumns = @"
        //    Id, FullName, Age, Gender, BloodGroup, Phone, Address,
        //    EmergencyContract, CreationTime, ModificationTime";

        private readonly IDbConnectionFactory _connectionFactory;

        public PatientRepository(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        /// <summary>
        /// Patient Registry dropdown: only the 3 columns it shows (code is built from Id).
        /// Patients already released (or released as deceased) are left out.
        /// Note: LINQ over the reader reads rows synchronously (reader.Read(), not ReadAsync()).
        /// </summary>
        public async Task<IEnumerable<PatientDropdownDto>> GetDropdownAsync()
        {
            const string sql = @"
                SELECT p.Id, p.FullName, p.Age
                FROM   dbo.Patient p
                WHERE  NOT EXISTS (
                           SELECT 1 FROM dbo.PatientRegistry r
                           WHERE  r.PatientId = p.Id
                             AND  r.Status IN (@Released, @Deceased))
                ORDER BY p.Id;";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@Released", SqlDbType.Int).Value = (int)RegistryStatus.Released;
            command.Parameters.Add("@Deceased", SqlDbType.Int).Value = (int)RegistryStatus.Deceased;
            await using var reader = await command.ExecuteReaderAsync();

            // ToList() is required: it reads every row now, before the reader and
            // connection are closed at the end of this method.
            return reader.Cast<IDataRecord>()
                         .Select(r =>
                         {
                             var id = r.GetInt64(0);
                             return new PatientDropdownDto
                             {
                                 Id = id,
                                 PatientCode = $"P{id:D4}",
                                 FullName = r.GetString(1),
                                 Age = r.GetInt32(2)
                             };
                         })
                         .ToList();
        }

        /// <summary>
        /// One page of the Patient List (OFFSET/FETCH). A page past the end is
        /// moved back to the last page in SQL, so "load last page" works too.
        /// Result set 1: TotalCount (matching rows) + the page actually used +
        /// AllCount (every patient). Result set 2: the rows.
        /// search (optional) matches code (P0001), name, phone, address or emergency contact.
        /// </summary>
        public async Task<PagedResult<PatientDto>> GetPagedAsync(int page, int pageSize, string? search)
        {
            const string sql = @"
                DECLARE @Matching TABLE (Id BIGINT PRIMARY KEY);
                INSERT INTO @Matching (Id)
                SELECT Id
                FROM   dbo.Patient
                WHERE  @Search IS NULL
                   OR  'P' + FORMAT(Id, '0000') LIKE @Search
                   OR  FullName LIKE @Search
                   OR  Phone LIKE @Search
                   OR  Address LIKE @Search
                   OR  EmergencyContract LIKE @Search;

                DECLARE @Total INT = (SELECT COUNT(*) FROM @Matching);
                DECLARE @LastPage INT = CASE WHEN @Total = 0 THEN 1
                                             ELSE (@Total + @PageSize - 1) / @PageSize END;
                IF @Page > @LastPage SET @Page = @LastPage;

                SELECT @Total AS TotalCount, @Page AS Page,
                       (SELECT COUNT(*) FROM dbo.Patient) AS AllCount;

                SELECT p.Id, p.FullName, p.Age, p.Gender, p.BloodGroup, p.Phone, p.Address, p.EmergencyContract
                FROM   dbo.Patient p
                JOIN   @Matching m ON m.Id = p.Id
                ORDER BY p.Id
                OFFSET (@Page - 1) * @PageSize ROWS
                FETCH NEXT @PageSize ROWS ONLY;";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@Page", SqlDbType.Int).Value = page;
            command.Parameters.Add("@PageSize", SqlDbType.Int).Value = pageSize;
            // "%text%" with LIKE wildcards in the text escaped ([, %, _ are literal)
            command.Parameters.Add("@Search", SqlDbType.NVarChar, 102).Value =
                string.IsNullOrEmpty(search)
                    ? DBNull.Value
                    : "%" + search.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%";

            await using var reader = await command.ExecuteReaderAsync();

            await reader.ReadAsync();
            var result = new PagedResult<PatientDto>
            {
                TotalCount = reader.GetInt32(0),
                Page = reader.GetInt32(1),
                PageSize = pageSize,
                AllCount = reader.GetInt32(2)
            };

            await reader.NextResultAsync();
            result.Items = reader.Cast<IDataRecord>().Select(MapToDto).ToList();

            return result;
        }

        public async Task<Patient?> GetByIdAsync(long id)
        {
            var sql = $"SELECT * FROM dbo.Patient WHERE Id = @Id;";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@Id", SqlDbType.BigInt).Value = id;

            await using var reader = await command.ExecuteReaderAsync();
            return await reader.ReadAsync() ? Map(reader) : null;
        }

        public async Task InsertAsync(Patient patient)
        {
            const string sql = @"
                INSERT INTO dbo.Patient
                    (FullName, Age, Gender, BloodGroup, Phone, Address, EmergencyContract, CreationTime, ModificationTime)
                VALUES
                    (@FullName, @Age, @Gender, @BloodGroup, @Phone, @Address, @EmergencyContract, GETDATE(), GETDATE())";

               

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);

            command.Parameters.Add("@FullName", SqlDbType.NVarChar, 60).Value = patient.FullName;
            command.Parameters.Add("@Age", SqlDbType.Int).Value = patient.Age;
            command.Parameters.Add("@Gender", SqlDbType.Int).Value = patient.Gender;
            command.Parameters.Add("@BloodGroup", SqlDbType.Int).Value = (object?)patient.BloodGroup ?? DBNull.Value;
            command.Parameters.Add("@Phone", SqlDbType.VarChar, 20).Value = (object?)patient.Phone ?? DBNull.Value;
            command.Parameters.Add("@Address", SqlDbType.VarChar, 150).Value = (object?)patient.Address ?? DBNull.Value;
            command.Parameters.Add("@EmergencyContract", SqlDbType.VarChar, 20).Value = (object?)patient.EmergencyContract ?? DBNull.Value;

             await command.ExecuteNonQueryAsync();
            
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

        // Row → PatientDto (display values: P0001, "Male", "B+")
        private static PatientDto MapToDto(IDataRecord reader)
        {
            var id = reader.GetInt64(reader.GetOrdinal("Id"));
            var gender = reader.GetInt32(reader.GetOrdinal("Gender"));
            var bloodGroup = GetNullableInt(reader, "BloodGroup");

            return new PatientDto
            {
                Id = id,
                PatientCode = $"P{id:D4}",
                FullName = reader.GetString(reader.GetOrdinal("FullName")),
                Age = reader.GetInt32(reader.GetOrdinal("Age")),
                Gender = Enum.IsDefined(typeof(Gender), gender) ? ((Gender)gender).ToString() : string.Empty,
                BloodGroup = bloodGroup is int bg && Enum.IsDefined(typeof(BloodGroup), bg)
                    ? ((BloodGroup)bg).ToDisplay()
                    : null,
                Phone = GetNullableString(reader, "Phone"),
                Address = GetNullableString(reader, "Address"),
                EmergencyContract = GetNullableString(reader, "EmergencyContract")
            };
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
