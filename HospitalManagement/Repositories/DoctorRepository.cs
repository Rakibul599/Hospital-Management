using System.Data;
using HospitalManagement.Data;
using HospitalManagement.Models.DTOs;
using HospitalManagement.Models.Entities;
using Microsoft.Data.SqlClient;

namespace HospitalManagement.Repositories
{
    public interface IDoctorRepository
    {
        /// <summary>
        /// Doctors with the given status, grouped by specialization (otherGroup when empty).
        /// Groups in the order their first doctor was added (by Id), otherGroup last,
        /// doctors by Id inside a group.
        /// </summary>
        Task<IEnumerable<DoctorGroupDto>> GetByStatusGroupedAsync(int status, string otherGroup);
        Task<Doctor?> GetByIdAsync(int id);
    }

    public class DoctorRepository : IDoctorRepository
    {
        private const string SelectColumns =
            "Id, FullName, Specialization, Status, CreationTime, ModificationTime";

        private readonly IDbConnectionFactory _connectionFactory;

        public DoctorRepository(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public async Task<IEnumerable<DoctorGroupDto>> GetByStatusGroupedAsync(int status, string otherGroup)
        {
            // Only the columns the dropdown needs. SQL decides the order; LINQ only groups.
            const string sql = @"
                WITH D AS (
                    SELECT  Id, FullName, Specialization,
                            ISNULL(NULLIF(TRIM(Specialization), N''), @OtherGroup) AS GroupKey
                    FROM    dbo.Doctors
                    WHERE   Status = @Status
                )
                SELECT  Id, FullName, Specialization,
                        FIRST_VALUE(GroupKey) OVER (PARTITION BY GroupKey ORDER BY Id) AS GroupName
                FROM    D
                ORDER BY CASE WHEN GroupKey = @OtherGroup THEN 1 ELSE 0 END,
                         MIN(Id) OVER (PARTITION BY GroupKey),
                         Id;";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@Status", SqlDbType.Int).Value = status;
            command.Parameters.Add("@OtherGroup", SqlDbType.NVarChar, 100).Value = otherGroup;

            await using var reader = await command.ExecuteReaderAsync();

            // GroupBy keeps the SQL order: groups in order of their first row, doctors in row order.
            // The final ToList() reads every row before the reader is closed.
            return reader.Cast<IDataRecord>()
                         .Select(r => new
                         {
                             GroupName = r.GetString(3),
                             Doctor = new DoctorDto
                             {
                                 Id = r.GetInt32(0),
                                 FullName = r.GetString(1),
                                 Specialization = r.IsDBNull(2) ? null : r.GetString(2)
                             }
                         })
                         .GroupBy(x => x.GroupName, StringComparer.OrdinalIgnoreCase)
                         .Select(g => new DoctorGroupDto
                         {
                             Specialization = g.Key,
                             Doctors = g.Select(x => x.Doctor).ToList()
                         })
                         .ToList();
        }

        public async Task<Doctor?> GetByIdAsync(int id)
        {
            var sql = $"SELECT {SelectColumns} FROM dbo.Doctors WHERE Id = @Id;";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@Id", SqlDbType.Int).Value = id;

            await using var reader = await command.ExecuteReaderAsync();
            return await reader.ReadAsync() ? Map(reader) : null;
        }

        private static Doctor Map(SqlDataReader reader)
        {
            var specOrdinal = reader.GetOrdinal("Specialization");
            var modOrdinal = reader.GetOrdinal("ModificationTime");

            return new Doctor
            {
                Id = reader.GetInt32(reader.GetOrdinal("Id")),
                FullName = reader.GetString(reader.GetOrdinal("FullName")),
                Specialization = reader.IsDBNull(specOrdinal) ? null : reader.GetString(specOrdinal),
                Status = reader.GetInt32(reader.GetOrdinal("Status")),
                CreationTime = reader.GetDateTime(reader.GetOrdinal("CreationTime")),
                ModificationTime = reader.IsDBNull(modOrdinal) ? null : reader.GetDateTime(modOrdinal)
            };
        }
    }
}
