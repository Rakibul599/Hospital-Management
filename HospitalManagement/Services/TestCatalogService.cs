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
        /// Active tests grouped by category ("Others" for none, listed last).
        /// No loop here: the repository already returns the groups.
        /// </summary>
        public Task<IEnumerable<TestCategoryGroupDto>> GetActiveGroupedAsync()
            => _testCatalogRepository.GetByStatusGroupedAsync((int)TestCatalogStatus.Active, OtherCategory);
    }
}
