using System.Text.RegularExpressions;
using HospitalManagement.Exceptions;
using HospitalManagement.Models.DTOs;
using HospitalManagement.Models.Entities;
using HospitalManagement.Models.Enums;
using HospitalManagement.Repositories;

namespace HospitalManagement.Services
{
    public interface IPatientService
    {
        Task<IEnumerable<PatientDropdownDto>> GetDropdownAsync();
        Task<PagedResult<PatientDto>> GetPagedAsync(PageRequest request);
        Task CreateAsync(PatientCreateDto dto);
    }
    public class PatientService : IPatientService
    {
        private const int FullNameMaxLength = 60;
        private const int PhoneMaxLength = 14;
        private const int AddressMaxLength = 150;
        private const int MinAge = 0;
        private const int MaxAge = 150;

        // English letters only, spaces, dot, hyphen, apostrophe
        private static readonly Regex NameRegex = new(@"^[A-Za-z\s.'\-]+$", RegexOptions.Compiled);
        // Optional +88 followed by 11 digits (11 or 14 characters total)
        private static readonly Regex PhoneRegex = new(@"^(\+88)?[0-9]{11}$", RegexOptions.Compiled);
        // VARCHAR columns only store ASCII safely
        private static readonly Regex AsciiRegex = new(@"^[\x20-\x7E]*$", RegexOptions.Compiled);

        private readonly IPatientRepository _patientRepository;

        public PatientService(IPatientRepository patientRepository)
        {
            _patientRepository = patientRepository;
        }

        // Patient Registry dropdown: Id, code, name, age only
        public Task<IEnumerable<PatientDropdownDto>> GetDropdownAsync() => _patientRepository.GetDropdownAsync();

        // Patient List: one page (page size 10/25/50/100, search and sort in SQL).
        // A page past the end is moved to the last page by the repository.
        public Task<PagedResult<PatientDto>> GetPagedAsync(PageRequest request)
            => _patientRepository.GetPagedAsync(request.Normalize());

        public async Task CreateAsync(PatientCreateDto dto)
        {
            Validate(dto);

            var patient = new Patient
            {
                FullName = dto.FullName!.Trim(),
                Age = int.Parse(dto.Age!.Trim()),
                Gender = dto.Gender!.Value,
                BloodGroup = dto.BloodGroup,
                Phone = NullIfEmpty(dto.Phone),
                Address = NullIfEmpty(dto.Address),
                EmergencyContract = NullIfEmpty(dto.EmergencyContract)
            };

            await _patientRepository.InsertAsync(patient);
          
        }

        // ---------------------------------------------------------------
        // Validation (fail-fast)
        // ---------------------------------------------------------------
        private static void Validate(PatientCreateDto dto)
        {
            // Full Name
            var fullName = dto.FullName?.Trim();
            if (string.IsNullOrEmpty(fullName))
                throw new AppValidationException(nameof(dto.FullName), "Full name is required.");
            if (fullName.Length > FullNameMaxLength)
                throw new AppValidationException(nameof(dto.FullName), $"Full name cannot exceed {FullNameMaxLength} characters.");
            if (NameRegex.IsMatch(fullName) == false)
                throw new AppValidationException(nameof(dto.FullName), "Full name can contain only English letters, spaces, dots, hyphens and apostrophes.");

            // Age
            var ageText = dto.Age?.Trim();
            if (string.IsNullOrEmpty(ageText))
                throw new AppValidationException(nameof(dto.Age), "Age is required.");
            if (int.TryParse(ageText, out var age) == false)
                throw new AppValidationException(nameof(dto.Age), "Age must be a whole number.");
            if (age < MinAge || age > MaxAge)
                throw new AppValidationException(nameof(dto.Age), $"Age must be between {MinAge} and {MaxAge}.");

            // Gender
            if (dto.Gender is null)
                throw new AppValidationException(nameof(dto.Gender), "Gender is required.");
            if (Enum.IsDefined(typeof(Gender), dto.Gender.Value) == false)
                throw new AppValidationException(nameof(dto.Gender), "Invalid gender selected.");

            // Blood Group (optional)
            if (dto.BloodGroup is not null && Enum.IsDefined(typeof(BloodGroup), dto.BloodGroup.Value) == false)
                throw new AppValidationException(nameof(dto.BloodGroup), "Invalid blood group selected.");

            // Phone & Emergency Contact (optional)
            ValidatePhone(dto.Phone, nameof(dto.Phone), "Phone");
            ValidatePhone(dto.EmergencyContract, nameof(dto.EmergencyContract), "Emergency contact");

            // Address (optional)
            var address = dto.Address?.Trim();
            if (string.IsNullOrEmpty(address) == false)
            {
                if (address.Length > AddressMaxLength)
                    throw new AppValidationException(nameof(dto.Address), $"Address cannot exceed {AddressMaxLength} characters.");
                if (AsciiRegex.IsMatch(address) == false)
                    throw new AppValidationException(nameof(dto.Address), "Address can contain only English letters, digits and common symbols.");
            }
        }

        private static void ValidatePhone(string? value, string field, string label)
        {
            var phone = value?.Trim();
            if (string.IsNullOrEmpty(phone)) return;

            if (PhoneRegex.IsMatch(phone) == false)
                throw new AppValidationException(field, $"{label} must be 11 digits or 14 characters with +88 (e.g. 01711000001 or +8801711000001).");
        }

        // ---------------------------------------------------------------
        // Mapping helpers
        // ---------------------------------------------------------------
        private static string? NullIfEmpty(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
