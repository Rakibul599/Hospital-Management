using System.Data;
using HospitalManagement.Data;
using HospitalManagement.Models.Entities;
using Microsoft.Data.SqlClient;

namespace HospitalManagement.Repositories
{
    public interface ITestCatalogRepository
    {
        /// <summary>
        /// Tests with the given status, with GroupName = category (otherGroup when empty).
        /// Ordered for the grouped dropdown: a group is placed by its smallest SortOrder,
        /// otherGroup last, tests by SortOrder, TestName inside a group.
        /// </summary>
        Task<IEnumerable<TestCatalog>> GetByStatusGroupedAsync(int status, string otherGroup);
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

        public async Task<IEnumerable<TestCatalog>> GetByStatusGroupedAsync(int status, string otherGroup)
        {
            var sql = $@"
                WITH T AS (
                    SELECT  {SelectColumns},
                            ISNULL(NULLIF(LTRIM(RTRIM(Category)), N''), @OtherGroup) AS GroupKey
                    FROM    dbo.TestCatalog
                    WHERE   Status = @Status
                )
                SELECT  {SelectColumns},
                        FIRST_VALUE(GroupKey) OVER (PARTITION BY GroupKey ORDER BY SortOrder, TestName) AS GroupName
                FROM    T
                ORDER BY CASE WHEN GroupKey = @OtherGroup THEN 1 ELSE 0 END,
                         MIN(SortOrder) OVER (PARTITION BY GroupKey),
                         GroupKey,
                         SortOrder,
                         TestName;";

            var tests = new List<TestCatalog>();

            await using var connection = await _connectionFactory.CreateOpenConnectionAsync();
            await using var command = new SqlCommand(sql, connection);
            command.Parameters.Add("@Status", SqlDbType.Int).Value = status;
            command.Parameters.Add("@OtherGroup", SqlDbType.NVarChar, 50).Value = otherGroup;

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var test = Map(reader);
                test.GroupName = reader.GetString(reader.GetOrdinal("GroupName"));
                tests.Add(test);
            }

            return tests;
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
