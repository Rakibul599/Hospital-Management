using System.Globalization;
using HospitalManagement.Exceptions;
using HospitalManagement.Models.DTOs;
using HospitalManagement.Models.Entities;
using HospitalManagement.Models.Enums;
using HospitalManagement.Repositories;

namespace HospitalManagement.Services
{
    public interface IMedicalTestService
    {
        Task<PagedResult<MedicalTestDto>> GetPagedAsync(PageRequest request);
        Task CreateAsync(MedicalTestCreateDto dto);
    }

    public class MedicalTestService : IMedicalTestService
    {
        private const int ResultRemarksMaxLength = 250;
        private const string DateInputFormat = "yyyy-MM-dd";

        private readonly IMedicalTestRepository _medicalTestRepository;
        private readonly IPatientRegistryRepository _registryRepository;
        private readonly ITestCatalogRepository _testCatalogRepository;

        public MedicalTestService(
            IMedicalTestRepository medicalTestRepository,
            IPatientRegistryRepository registryRepository,
            ITestCatalogRepository testCatalogRepository)
        {
            _medicalTestRepository = medicalTestRepository;
            _registryRepository = registryRepository;
            _testCatalogRepository = testCatalogRepository;
        }

        // One page of the list (paging, search, sort in SQL)
        public Task<PagedResult<MedicalTestDto>> GetPagedAsync(PageRequest request)
            => _medicalTestRepository.GetPagedAsync(request.Normalize());

        public async Task CreateAsync(MedicalTestCreateDto dto)
        {
            var test = await ValidateAsync(dto);

            await _medicalTestRepository.InsertAsync(test);
        }

        // ---------------------------------------------------------------
        // Validation (fail-fast: cheap field checks before DB checks)
        // ---------------------------------------------------------------
        private async Task<MedicalTest> ValidateAsync(MedicalTestCreateDto dto)
        {
            if (dto.RegistryId is not long registryId)
                throw new AppValidationException(nameof(dto.RegistryId), "Patient registry is required.");
            if (dto.TestId is not int testId)
                throw new AppValidationException(nameof(dto.TestId), "Test name is required.");

            var dateText = dto.TestDate?.Trim();
            if (string.IsNullOrEmpty(dateText))
                throw new AppValidationException(nameof(dto.TestDate), "Test date is required.");
            if (DateTime.TryParseExact(dateText, DateInputFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var testDate) == false)
                throw new AppValidationException(nameof(dto.TestDate), "Test date is not a valid date.");
            if (testDate.Date > DateTime.Today)
                throw new AppValidationException(nameof(dto.TestDate), "Test date cannot be in the future.");

            var remarks = dto.ResultRemarks?.Trim();
            if (string.IsNullOrEmpty(remarks) == false && remarks.Length > ResultRemarksMaxLength)
                throw new AppValidationException(nameof(dto.ResultRemarks), $"Result / remarks cannot exceed {ResultRemarksMaxLength} characters.");

            // DB checks
            if (await _registryRepository.ExistsAsync(registryId) == false)
                throw new AppValidationException(nameof(dto.RegistryId), "Selected patient registry does not exist.");
            if (await _registryRepository.HasStatusAsync(registryId, (int)RegistryStatus.Admitted) == false)
                throw new AppValidationException(nameof(dto.RegistryId), "Tests can be added only for admitted patients.");
            if (await _registryRepository.IsBeforeAdmitDateAsync(registryId, testDate))
                throw new AppValidationException(nameof(dto.TestDate), "Test date cannot be before the admit date.");

            if (await _testCatalogRepository.ExistsAsync(testId) == false)
                throw new AppValidationException(nameof(dto.TestId), "Selected test does not exist.");
            if (await _testCatalogRepository.HasStatusAsync(testId, (int)TestCatalogStatus.Active) == false)
                throw new AppValidationException(nameof(dto.TestId), "Selected test is not available.");

            return new MedicalTest
            {
                RegistryId = registryId,
                TestId = testId,
                TestDate = testDate.Date,
                ResultRemarks = string.IsNullOrEmpty(remarks) ? null : remarks
            };
        }
    }
}
