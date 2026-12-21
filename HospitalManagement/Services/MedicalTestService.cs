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
        // Validation: returns a ready-to-insert entity or throws
        // AppValidationException with every field error.
        // ---------------------------------------------------------------
        private async Task<MedicalTest> ValidateAsync(MedicalTestCreateDto dto)
        {
            var errors = new Dictionary<string, List<string>>();
            void Add(string field, string message)
            {
                if (!errors.TryGetValue(field, out var list))
                    errors[field] = list = new List<string>();
                list.Add(message);
            }

            // Patient registry: required, must exist, patient must still be admitted (true/false checks)
            var registryOk = false;
            if (dto.RegistryId is not long registryId)
            {
                Add(nameof(dto.RegistryId), "Patient registry is required.");
            }
            else if (!await _registryRepository.ExistsAsync(registryId))
            {
                Add(nameof(dto.RegistryId), "Selected patient registry does not exist.");
            }
            else if (!await _registryRepository.HasStatusAsync(registryId, (int)RegistryStatus.Admitted))
            {
                Add(nameof(dto.RegistryId), "Tests can be added only for admitted patients.");
            }
            else
            {
                registryOk = true;
            }

            // Test: required, must exist and be active (true/false checks).
            // The price is taken from the catalog when the record is inserted.
            if (dto.TestId is not int testId)
            {
                Add(nameof(dto.TestId), "Test name is required.");
            }
            else if (!await _testCatalogRepository.ExistsAsync(testId))
            {
                Add(nameof(dto.TestId), "Selected test does not exist.");
            }
            else if (!await _testCatalogRepository.HasStatusAsync(testId, (int)TestCatalogStatus.Active))
            {
                Add(nameof(dto.TestId), "Selected test is not available.");
            }

            // Test date: required, valid, not before admit date, not in the future
            DateTime testDate = default;
            var dateText = dto.TestDate?.Trim();
            if (string.IsNullOrEmpty(dateText))
                Add(nameof(dto.TestDate), "Test date is required.");
            else if (!DateTime.TryParseExact(dateText, DateInputFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out testDate))
                Add(nameof(dto.TestDate), "Test date is not a valid date.");
            else if (testDate.Date > DateTime.Today)
                Add(nameof(dto.TestDate), "Test date cannot be in the future.");
            else if (registryOk && await _registryRepository.IsBeforeAdmitDateAsync(dto.RegistryId!.Value, testDate))
                Add(nameof(dto.TestDate), "Test date cannot be before the admit date.");

            // Result / remarks: optional, max 250 (NVARCHAR, any language)
            var remarks = dto.ResultRemarks?.Trim();
            if (!string.IsNullOrEmpty(remarks) && remarks.Length > ResultRemarksMaxLength)
                Add(nameof(dto.ResultRemarks), $"Result / remarks cannot exceed {ResultRemarksMaxLength} characters.");

            if (errors.Count > 0)
            {
                throw new AppValidationException(
                    errors.ToDictionary(e => e.Key, e => e.Value.ToArray()));
            }

            return new MedicalTest
            {
                RegistryId = dto.RegistryId!.Value,
                TestId = dto.TestId!.Value,
                TestDate = testDate.Date,
                ResultRemarks = string.IsNullOrEmpty(remarks) ? null : remarks
            };
        }
    }
}
