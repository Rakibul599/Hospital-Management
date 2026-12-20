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
        Task<IEnumerable<PatientDto>> GetAllAsync();
        Task<PatientDto> GetByIdAsync(long id);
        Task<PatientDto> CreateAsync(PatientCreateDto dto);
    }
    public class PatientService : IPatientService
    {
        private const int FullNameMaxLength = 60;
        private const int PhoneMaxLength = 20;
        private const int AddressMaxLength = 150;
        private const int MinAge = 0;
        private const int MaxAge = 150;

        // Letters (any language), spaces, dot, hyphen, apostrophe
        private static readonly Regex NameRegex = new(@"^[\p{L}\s.'\-]+$", RegexOptions.Compiled);
        // Digits with optional leading +, allowing spaces and hyphens; 6-15 digits in total
        private static readonly Regex PhoneRegex = new(@"^\+?[0-9\s\-]+$", RegexOptions.Compiled);
        // VARCHAR columns only store ASCII safely
        private static readonly Regex AsciiRegex = new(@"^[\x20-\x7E]*$", RegexOptions.Compiled);

        private readonly IPatientRepository _patientRepository;

        public PatientService(IPatientRepository patientRepository)
        {
            _patientRepository = patientRepository;
        }

        public async Task<IEnumerable<PatientDto>> GetAllAsync()
        {
            var patients = await _patientRepository.GetAllAsync();
            var result = new List<PatientDto>();
            foreach (var item in patients)
            {
                result.Add(ToDto(item));
            }
            return result;
        }

        public async Task<PatientDto> GetByIdAsync(long id)
        {
            var patient = await _patientRepository.GetByIdAsync(id)
                ?? throw new NotFoundException($"Patient with id {id} was not found.");
            return ToDto(patient);
        }

        public async Task<PatientDto> CreateAsync(PatientCreateDto dto)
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

            patient.Id = await _patientRepository.InsertAsync(patient);
            return ToDto(patient);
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
                Add(nameof(dto.FullName), "Full name can contain only letters, spaces, dots, hyphens and apostrophes.");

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

            if (phone.Length > PhoneMaxLength)
            {
                add(field, $"{label} cannot exceed {PhoneMaxLength} characters.");
                return;
            }

            var digitCount = phone.Count(char.IsAsciiDigit);
            if (!PhoneRegex.IsMatch(phone) || digitCount < 6 || digitCount > 15)
                add(field, $"{label} must be a valid phone number (e.g. 01711-000001).");
        }

        // ---------------------------------------------------------------
        // Mapping helpers
        // ---------------------------------------------------------------
        private static string? NullIfEmpty(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private static PatientDto ToDto(Patient p) => new()
        {
            Id = p.Id,
            PatientCode = $"P{p.Id:D4}",
            FullName = p.FullName,
            Age = p.Age,
            Gender = Enum.IsDefined(typeof(Gender), p.Gender) ? ((Gender)p.Gender).ToString() : string.Empty,
            BloodGroup = p.BloodGroup is int bg && Enum.IsDefined(typeof(BloodGroup), bg)
                ? ((BloodGroup)bg).ToDisplay()
                : null,
            Phone = p.Phone,
            Address = p.Address,
            EmergencyContract = p.EmergencyContract
        };
    }
}
