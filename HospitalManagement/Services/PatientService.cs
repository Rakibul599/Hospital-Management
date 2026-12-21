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
        Task<PagedResult<PatientDto>> GetPagedAsync(int page, int pageSize, string? search);
        Task CreateAsync(PatientCreateDto dto);
    }
    public class PatientService : IPatientService
    {
        private const int FullNameMaxLength = 60;
        private const int PhoneMaxLength = 14;
        private const int AddressMaxLength = 150;
        private const int MinAge = 0;
        private const int MaxAge = 150;
        private const int DefaultPageSize = 10;
        private static readonly int[] AllowedPageSizes = [10, 25, 50, 100];
        private const int MaxSearchLength = 100;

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

        // Patient List: page size chosen on the page (10/25/50/100, anything else -> 10).
        // A page past the end is moved to the last page by the repository.
        public Task<PagedResult<PatientDto>> GetPagedAsync(int page, int pageSize, string? search)
        {
            if (!AllowedPageSizes.Contains(pageSize)) pageSize = DefaultPageSize;

            search = search?.Trim();
            if (search?.Length > MaxSearchLength) search = search[..MaxSearchLength];

            return _patientRepository.GetPagedAsync(page < 1 ? 1 : page, pageSize, search);
        }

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
        // Validation
        // ---------------------------------------------------------------
        private static void Validate(PatientCreateDto dto)
        {
            var errors = new Dictionary<string, List<string>>();
            void Add(string field, string message)
            {
                if (!errors.TryGetValue(field, out var list))
                    errors[field] = list = new List<string>();
                list.Add(message);
            }

            // Full Name
            var fullName = dto.FullName?.Trim();
            if (string.IsNullOrEmpty(fullName))
                Add(nameof(dto.FullName), "Full name is required.");
            else if (fullName.Length > FullNameMaxLength)
                Add(nameof(dto.FullName), $"Full name cannot exceed {FullNameMaxLength} characters.");
            else if (!NameRegex.IsMatch(fullName))
                Add(nameof(dto.FullName), "Full name can contain only English letters, spaces, dots, hyphens and apostrophes.");

            // Age
            var ageText = dto.Age?.Trim();
            if (string.IsNullOrEmpty(ageText))
                Add(nameof(dto.Age), "Age is required.");
            else if (!int.TryParse(ageText, out var age))
                Add(nameof(dto.Age), "Age must be a whole number.");
            else if (age < MinAge || age > MaxAge)
                Add(nameof(dto.Age), $"Age must be between {MinAge} and {MaxAge}.");

            // Gender
            if (dto.Gender is null)
                Add(nameof(dto.Gender), "Gender is required.");
            else if (!Enum.IsDefined(typeof(Gender), dto.Gender.Value))
                Add(nameof(dto.Gender), "Invalid gender selected.");

            // Blood Group (optional)
            if (dto.BloodGroup is not null && !Enum.IsDefined(typeof(BloodGroup), dto.BloodGroup.Value))
                Add(nameof(dto.BloodGroup), "Invalid blood group selected.");

            // Phone (optional)
            ValidatePhone(dto.Phone, nameof(dto.Phone), "Phone", Add);

            // Address (optional)
            var address = dto.Address?.Trim();
            if (!string.IsNullOrEmpty(address))
            {
                if (address.Length > AddressMaxLength)
                    Add(nameof(dto.Address), $"Address cannot exceed {AddressMaxLength} characters.");
                else if (!AsciiRegex.IsMatch(address))
                    Add(nameof(dto.Address), "Address can contain only English letters, digits and common symbols.");
            }

            // Emergency Contact (optional)
            ValidatePhone(dto.EmergencyContract, nameof(dto.EmergencyContract), "Emergency contact", Add);

            if (errors.Count > 0)
            {
                throw new AppValidationException(
                    errors.ToDictionary(e => e.Key, e => e.Value.ToArray()));
            }
        }

        private static void ValidatePhone(string? value, string field, string label, Action<string, string> add)
        {
            var phone = value?.Trim();
            if (string.IsNullOrEmpty(phone)) return;

            if (!PhoneRegex.IsMatch(phone))
                add(field, $"{label} must be 11 digits or 14 characters with +88 (e.g. 01711000001 or +8801711000001).");
        }

        // ---------------------------------------------------------------
        // Mapping helpers
        // ---------------------------------------------------------------
        private static string? NullIfEmpty(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
