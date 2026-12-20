using System.Data;
using HospitalManagement.Data;
using HospitalManagement.Models.DTOs;
using HospitalManagement.Models.Entities;
using Microsoft.Data.SqlClient;

namespace HospitalManagement.Repositories
{
    public interface ITestCatalogRepository
    {
        /// <summary>
        /// Tests with the given status, grouped by category (otherGroup when empty).
        /// A group is placed by its smallest SortOrder, otherGroup last,
        /// tests by SortOrder, TestName inside a group.
        /// </summary>
        Task<IEnumerable<TestCategoryGroupDto>> GetByStatusGroupedAsync(int status, string otherGroup);
        Task<TestCatalog?> GetByIdAsync(int id);
    }

    public class TestCatalogRepository : ITestCatalogRepository
    {
        private const string SelectColumns =
            "Id, TestName, TestAmount, Category, SortOrder, Status, CreationTime, ModificationTime";

        private readonly IDbConnectionFactory _connectionFactory;

        public TestCatalogRepository(IDbConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public async Task<IEnumerable<TestCategoryGroupDto>> GetByStatusGroupedAsync(int status, string otherGroup)
        {
            // Only the columns the dropdown needs. SQL decides the order; LINQ only groups.
            const string sql = @"
                WITH T AS (
                    SELECT  Id, TestName, TestAmount, SortOrder,
                            ISNULL(NULLIF(LTRIM(RTRIM(Category)), N''), @OtherGroup) AS GroupKey
                    FROM    dbo.TestCatalog
                    WHERE   Status = @Status
                )
                SELECT  Id, TestName, TestAmount,
                        FIRST_VALUE(GroupKey) OVER (PARTITION BY GroupKey ORDER BY SortOrder, TestName) AS GroupName
                FROM    T
                ORDER BY CASE WHEN GroupKey = @OtherGroup THEN 1 ELSE 0 END,
                         MIN(SortOrder) OVER (PARTITION BY GroupKey),
                         GroupKey,
                         SortOrder,
                         TestName;";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@Status", SqlDbType.Int).Value = status;
            command.Parameters.Add("@OtherGroup", SqlDbType.NVarChar, 50).Value = otherGroup;

            await using var reader = await command.ExecuteReaderAsync();

            // GroupBy keeps the SQL order: groups in order of their first row, tests in row order.
            // The final ToList() reads every row before the reader is closed.
            return reader.Cast<IDataRecord>()
                         .Select(r => new
                         {
                             GroupName = r.GetString(3),
                             Test = new TestCatalogDto
                             {
                                 Id = r.GetInt32(0),
                                 TestName = r.GetString(1),
                                 TestAmount = r.GetDecimal(2)
                             }
                         })
                         .GroupBy(x => x.GroupName, StringComparer.OrdinalIgnoreCase)
                         .Select(g => new TestCategoryGroupDto
                         {
                             Category = g.Key,
                             Tests = g.Select(x => x.Test).ToList()
                         })
                         .ToList();
        }

        public async Task<TestCatalog?> GetByIdAsync(int id)
        {
            var sql = $"SELECT {SelectColumns} FROM dbo.TestCatalog WHERE Id = @Id;";

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@Id", SqlDbType.Int).Value = id;

            await using var reader = await command.ExecuteReaderAsync();
            return await reader.ReadAsync() ? Map(reader) : null;
        }

        private static TestCatalog Map(SqlDataReader reader) => new()
        {
            Id = reader.GetInt32(reader.GetOrdinal("Id")),
            TestName = reader.GetString(reader.GetOrdinal("TestName")),
            TestAmount = reader.GetDecimal(reader.GetOrdinal("TestAmount")),
            Category = reader.IsDBNull(reader.GetOrdinal("Category")) ? null : reader.GetString(reader.GetOrdinal("Category")),
            SortOrder = reader.GetInt32(reader.GetOrdinal("SortOrder")),
            Status = reader.GetInt32(reader.GetOrdinal("Status")),
            CreationTime = reader.GetDateTime(reader.GetOrdinal("CreationTime")),
            ModificationTime = reader.GetDateTime(reader.GetOrdinal("ModificationTime"))
        };
    }
}
