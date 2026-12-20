using HospitalManagement.Models.DTOs;
using HospitalManagement.Models.Enums;
using HospitalManagement.Repositories;

namespace HospitalManagement.Services
{
    public interface ITestCatalogService
    {
        Task<IEnumerable<TestCategoryGroupDto>> GetActiveGroupedAsync();
    }

    public class TestCatalogService : ITestCatalogService
    {
        private const string OtherCategory = "Others";

        private readonly ITestCatalogRepository _testCatalogRepository;

        public TestCatalogService(ITestCatalogRepository testCatalogRepository)
        {
            _testCatalogRepository = testCatalogRepository;
        }

        /// <summary>
        /// Active tests grouped by category. The SQL query gives each test its group
        /// name and returns them already in group order (a group is placed by its
        /// smallest SortOrder, "Others" last), so here a new group starts whenever
        /// the group name changes.
        /// </summary>
        public async Task<IEnumerable<TestCategoryGroupDto>> GetActiveGroupedAsync()
        {
            var tests = await _testCatalogRepository.GetByStatusGroupedAsync((int)TestCatalogStatus.Active, OtherCategory);

            var groups = new List<TestCategoryGroupDto>();
            List<TestCatalogDto>? current = null;

            foreach (var t in tests)
            {
                var groupName = t.GroupName ?? OtherCategory;

                if (current is null || !string.Equals(groups[^1].Category, groupName, StringComparison.OrdinalIgnoreCase))
                {
                    current = new List<TestCatalogDto>();
                    groups.Add(new TestCategoryGroupDto { Category = groupName, Tests = current });
                }

                current.Add(new TestCatalogDto
                {
                    Id = t.Id,
                    TestName = t.TestName,
                    TestAmount = t.TestAmount,
                    Category = t.Category
                });
            }

            return groups;
        }
    }
}
