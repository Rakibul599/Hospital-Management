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
        Task<IEnumerable<MedicalTestDto>> GetAllAsync();
        Task<MedicalTestDto> GetByIdAsync(long id);
        Task<MedicalTestDto> CreateAsync(MedicalTestCreateDto dto);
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

        public async Task<IEnumerable<MedicalTestDto>> GetAllAsync()
        {
            var tests = await _medicalTestRepository.GetAllAsync();
            var result = new List<MedicalTestDto>();
            foreach (var item in tests)
            {
                result.Add(ToDto(item));
            }
            return result;
        }

        public async Task<MedicalTestDto> GetByIdAsync(long id)
        {
            var test = await _medicalTestRepository.GetByIdAsync(id)
                ?? throw new NotFoundException($"Medical test with id {id} was not found.");
            return ToDto(test);
        }

        public async Task<MedicalTestDto> CreateAsync(MedicalTestCreateDto dto)
        {
            var test = await ValidateAsync(dto);

            var newId = await _medicalTestRepository.InsertAsync(test);
            return await GetByIdAsync(newId);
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

            // Patient registry: required, must exist, patient must still be admitted
            PatientRegistry? registry = null;
            if (dto.RegistryId is null)
            {
                Add(nameof(dto.RegistryId), "Patient registry is required.");
            }
            else
            {
                registry = await _registryRepository.GetByIdAsync(dto.RegistryId.Value);
                if (registry is null)
                    Add(nameof(dto.RegistryId), "Selected patient registry does not exist.");
                else if (registry.Status != (int)RegistryStatus.Admitted)
                    Add(nameof(dto.RegistryId), "Tests can be added only for admitted patients.");
            }

            // Test: required, must exist and be active
            TestCatalog? catalog = null;
            if (dto.TestId is null)
            {
                Add(nameof(dto.TestId), "Test name is required.");
            }
            else
            {
                catalog = await _testCatalogRepository.GetByIdAsync(dto.TestId.Value);
                if (catalog is null)
                    Add(nameof(dto.TestId), "Selected test does not exist.");
                else if (catalog.Status != (int)TestCatalogStatus.Active)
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
            else if (registry is not null && testDate.Date < registry.AdmitDate.Date)
                Add(nameof(dto.TestDate), $"Test date cannot be before the admit date ({FormatDate(registry.AdmitDate)}).");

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
                RegistryId = registry!.Id,
                TestId = catalog!.Id,
                TestDate = testDate.Date,
                TestAmount = catalog.TestAmount,   // price always from the catalog
                ResultRemarks = string.IsNullOrEmpty(remarks) ? null : remarks
            };
        }

        // ---------------------------------------------------------------
        // Mapping helpers
        // ---------------------------------------------------------------
        private static MedicalTestDto ToDto(MedicalTest m) => new()
        {
            Id = m.Id,
            TestCode = $"T{m.Id:D4}",
            RegistryId = m.RegistryId,
            RegistryCode = $"H{m.RegistryId:D4}",
            PatientName = m.PatientName ?? string.Empty,
            TestId = m.TestId,
            TestName = m.TestName ?? string.Empty,
            TestDate = FormatDate(m.TestDate),
            TestAmount = m.TestAmount,
            ResultRemarks = m.ResultRemarks
        };

        private static string FormatDate(DateTime value) =>
            value.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);
    }
}
