using System.Globalization;
using System.Text.RegularExpressions;
using HospitalManagement.Exceptions;
using HospitalManagement.Models.DTOs;
using HospitalManagement.Models.Entities;
using HospitalManagement.Models.Enums;
using HospitalManagement.Repositories;

namespace HospitalManagement.Services
{
    public interface IPatientRegistryService
    {
        Task<IEnumerable<PatientRegistryDto>> GetAllAsync();
        Task<IEnumerable<PatientRegistryDto>> GetAdmittedAsync();
        Task<PatientRegistryDto> CreateAsync(PatientRegistryCreateDto dto);
        Task<ReleaseBillDto> GetReleaseBillAsync(long id, string? releaseDate);
        Task<PatientRegistryDto> ReleaseAsync(long id, PatientRegistryReleaseDto dto);
    }

    public class PatientRegistryService : IPatientRegistryService
    {
        private const int DiagnosisMaxLength = 200;
        private const int CabinNoMaxLength = 50;
        private const int ReasonOfDeathMaxLength = 200;
        private const decimal MaxAmount = 99_999_999.99m;   // DECIMAL(10, 2)
        private const string DateInputFormat = "yyyy-MM-dd";
        private static readonly string[] ReleaseDateFormats = ["yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss"];

        // VARCHAR columns only store ASCII safely
        private static readonly Regex AsciiRegex = new(@"^[\x20-\x7E]*$", RegexOptions.Compiled);
        // Letters, digits, hyphen, slash, space (e.g. C-204, ICU-3, W-12)
        private static readonly Regex CabinRegex = new(@"^[A-Za-z0-9\-/ ]+$", RegexOptions.Compiled);

        private readonly IPatientRegistryRepository _registryRepository;
        private readonly IPatientRepository _patientRepository;
        private readonly IDoctorRepository _doctorRepository;

        public PatientRegistryService(
            IPatientRegistryRepository registryRepository,
            IPatientRepository patientRepository,
            IDoctorRepository doctorRepository)
        {
            _registryRepository = registryRepository;
            _patientRepository = patientRepository;
            _doctorRepository = doctorRepository;
        }

        public async Task<IEnumerable<PatientRegistryDto>> GetAllAsync()
        {
            var list = await _registryRepository.GetAllAsync();
            var result = new List<PatientRegistryDto>();
            foreach (var item in list)
            {
                result.Add(ToDto(item));
            }
            return result;
        }

        public async Task<IEnumerable<PatientRegistryDto>> GetAdmittedAsync()
        {
            var list = await _registryRepository.GetByStatusAsync((int)RegistryStatus.Admitted);
            var result = new List<PatientRegistryDto>();
            foreach (var item in list)
            {
                result.Add(ToDto(item));
            }
            return result;
        }

        // Reads a saved registry back (with patient/doctor names) after Create / Release
        private async Task<PatientRegistryDto> GetByIdAsync(long id)
        {
            var registry = await _registryRepository.GetByIdAsync(id)
                ?? throw new NotFoundException($"Patient registry with id {id} was not found.");
            return ToDto(registry);
        }

        public async Task<PatientRegistryDto> CreateAsync(PatientRegistryCreateDto dto)
        {
            var registry = await ValidateAsync(dto);

            var newId = await _registryRepository.InsertAsync(registry);
            return await GetByIdAsync(newId);
        }

        // ---------------------------------------------------------------
        // Release
        // ---------------------------------------------------------------

        /// <summary>
        /// Bill if the patient is released at the given date (used by the Release modal).
        /// </summary>
        public async Task<ReleaseBillDto> GetReleaseBillAsync(long id, string? releaseDate)
        {
            var registry = await GetAdmittedRegistryAsync(id);

            var errors = new Dictionary<string, List<string>>();
            var release = ParseReleaseDate(releaseDate, registry.AdmitDate, (f, m) => AddError(errors, f, m));
            ThrowIfErrors(errors);

            return BuildBill(registry, release!.Value);
        }

        public async Task<PatientRegistryDto> ReleaseAsync(long id, PatientRegistryReleaseDto dto)
        {
            var registry = await GetAdmittedRegistryAsync(id);

            var errors = new Dictionary<string, List<string>>();
            void Add(string field, string message) => AddError(errors, field, message);

            var releaseDate = ParseReleaseDate(dto.ReleaseDate, registry.AdmitDate, Add);
            var payment = ParseAmount(dto.PaymentAmount, nameof(dto.PaymentAmount), "Payment amount", required: true, Add);

            // Payment must clear the due exactly
            if (releaseDate is DateTime rd && !errors.ContainsKey(nameof(dto.PaymentAmount)))
            {
                var bill = BuildBill(registry, rd);
                if (payment != bill.DueAmount)
                    Add(nameof(dto.PaymentAmount), $"Payment amount must be exactly ৳ {bill.DueAmount:N2}.");
            }

            // Death information (only when the patient is deceased)
            DateTime? dateOfDeath = null;
            string? reasonOfDeath = null;
            if (dto.IsDeceased)
            {
                dateOfDeath = ParseDateOfDeath(dto.DateOfDeath, registry.AdmitDate, releaseDate, Add);
                reasonOfDeath = ValidateReasonOfDeath(dto.ReasonOfDeath, Add);
            }

            ThrowIfErrors(errors);

            var newStatus = dto.IsDeceased ? RegistryStatus.Deceased : RegistryStatus.Released;
            var updated = await _registryRepository.ReleaseAsync(
                id, releaseDate!.Value, (int)newStatus, payment,
                dateOfDeath, reasonOfDeath, (int)RegistryStatus.Admitted);

            if (!updated)
                throw SingleError("request", "This patient has already been released.");

            return await GetByIdAsync(id);
        }

        private async Task<PatientRegistry> GetAdmittedRegistryAsync(long id)
        {
            var registry = await _registryRepository.GetByIdAsync(id)
                ?? throw new NotFoundException($"Patient registry with id {id} was not found.");

            if (registry.Status != (int)RegistryStatus.Admitted)
                throw SingleError("request", "This patient has already been released.");

            return registry;
        }

        /// <summary>
        /// Release date: required, yyyy-MM-ddTHH:mm, not before admit date, not in the future.
        /// </summary>
        private static DateTime? ParseReleaseDate(string? value, DateTime admitDate, Action<string, string> add)
        {
            const string field = nameof(PatientRegistryReleaseDto.ReleaseDate);
            var text = value?.Trim();

            if (string.IsNullOrEmpty(text))
            {
                add(field, "Release date is required.");
                return null;
            }

            if (!DateTime.TryParseExact(text, ReleaseDateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                add(field, "Release date is not a valid date and time.");
                return null;
            }

            date = date.AddSeconds(-date.Second);   // minute precision

            if (date < admitDate)
            {
                add(field, $"Release date cannot be before the admit date ({FormatDate(admitDate)}).");
                return null;
            }

            if (date > DateTime.Now.AddMinutes(1))
            {
                add(field, "Release date cannot be in the future.");
                return null;
            }

            return date;
        }

        /// <summary>
        /// Date of death: required, yyyy-MM-dd, between admit date and release date, not in the future.
        /// </summary>
        private static DateTime? ParseDateOfDeath(string? value, DateTime admitDate, DateTime? releaseDate, Action<string, string> add)
        {
            const string field = nameof(PatientRegistryReleaseDto.DateOfDeath);
            var text = value?.Trim();

            if (string.IsNullOrEmpty(text))
            {
                add(field, "Date of death is required.");
                return null;
            }

            if (!DateTime.TryParseExact(text, DateInputFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                add(field, "Date of death is not a valid date.");
                return null;
            }

            if (date.Date < admitDate.Date)
                add(field, $"Date of death cannot be before the admit date ({FormatDate(admitDate.Date)}).");
            else if (date.Date > DateTime.Today)
                add(field, "Date of death cannot be in the future.");
            else if (releaseDate is DateTime rd && date.Date > rd.Date)
                add(field, "Date of death cannot be after the release date.");
            else
                return date.Date;

            return null;
        }

        /// <summary>
        /// Reason of death: required, max 200, ASCII (VARCHAR column).
        /// </summary>
        private static string? ValidateReasonOfDeath(string? value, Action<string, string> add)
        {
            const string field = nameof(PatientRegistryReleaseDto.ReasonOfDeath);
            var reason = value?.Trim();

            if (string.IsNullOrEmpty(reason))
                add(field, "Reason of death is required.");
            else if (reason.Length > ReasonOfDeathMaxLength)
                add(field, $"Reason of death cannot exceed {ReasonOfDeathMaxLength} characters.");
            else if (!AsciiRegex.IsMatch(reason))
                add(field, "Reason of death can contain only English letters, digits and common symbols.");
            else
                return reason;

            return null;
        }

        private static ReleaseBillDto BuildBill(PatientRegistry r, DateTime endDate)
        {
            var days = BillingCalculator.CalculateDays(r.AdmitDate, endDate);
            var total = BillingCalculator.CalculateTotal(r.CabinFeePerDay, days, r.DoctorFee, r.OtherCharges, r.TestsTotal);

            return new ReleaseBillDto
            {
                Days = days,
                TotalAmount = total,
                PaidAmount = r.PaidAmount,
                DueAmount = BillingCalculator.CalculateDue(total, r.PaidAmount)
            };
        }

        private static void AddError(Dictionary<string, List<string>> errors, string field, string message)
        {
            if (!errors.TryGetValue(field, out var list))
                errors[field] = list = new List<string>();
            list.Add(message);
        }

        private static void ThrowIfErrors(Dictionary<string, List<string>> errors)
        {
            if (errors.Count > 0)
                throw new AppValidationException(errors.ToDictionary(e => e.Key, e => e.Value.ToArray()));
        }

        private static AppValidationException SingleError(string field, string message) =>
            new(new Dictionary<string, string[]> { [field] = [message] });

        // ---------------------------------------------------------------
        // Validation: returns a ready-to-insert entity or throws
        // AppValidationException with every field error.
        // ---------------------------------------------------------------
        private async Task<PatientRegistry> ValidateAsync(PatientRegistryCreateDto dto)
        {
            var errors = new Dictionary<string, List<string>>();
            void Add(string field, string message)
            {
                if (!errors.TryGetValue(field, out var list))
                    errors[field] = list = new List<string>();
                list.Add(message);
            }

            // Patient: required, must exist, must not be admitted already
            if (dto.PatientId is null)
            {
                Add(nameof(dto.PatientId), "Patient is required.");
            }
            else if (await _patientRepository.GetByIdAsync(dto.PatientId.Value) is null)
            {
                Add(nameof(dto.PatientId), "Selected patient does not exist.");
            }
            else if (await _registryRepository.PatientHasStatusAsync(dto.PatientId.Value, (int)RegistryStatus.Admitted))
            {
                Add(nameof(dto.PatientId), "This patient is already admitted.");
            }
            else if (await _registryRepository.PatientHasStatusAsync(dto.PatientId.Value, (int)RegistryStatus.Released)
                  || await _registryRepository.PatientHasStatusAsync(dto.PatientId.Value, (int)RegistryStatus.Deceased))
            {
                Add(nameof(dto.PatientId), "This patient has already been released.");
            }

            // Admit date: required, valid, not in the future
            DateTime admitDate = default;
            var admitText = dto.AdmitDate?.Trim();
            if (string.IsNullOrEmpty(admitText))
                Add(nameof(dto.AdmitDate), "Admit date is required.");
            else if (!DateTime.TryParseExact(admitText, DateInputFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out admitDate))
                Add(nameof(dto.AdmitDate), "Admit date is not a valid date.");
            else if (admitDate.Date > DateTime.Today)
                Add(nameof(dto.AdmitDate), "Admit date cannot be in the future.");
            else if (admitDate.Year < 2000)
                Add(nameof(dto.AdmitDate), "Admit date is too far in the past.");

            // Diagnosis: required, max 200, ASCII
            var diagnosis = dto.Diagnosis?.Trim();
            if (string.IsNullOrEmpty(diagnosis))
                Add(nameof(dto.Diagnosis), "Diagnosis / reason is required.");
            else if (diagnosis.Length > DiagnosisMaxLength)
                Add(nameof(dto.Diagnosis), $"Diagnosis cannot exceed {DiagnosisMaxLength} characters.");
            else if (!AsciiRegex.IsMatch(diagnosis))
                Add(nameof(dto.Diagnosis), "Diagnosis can contain only English letters, digits and common symbols.");

            // Doctor: required, must exist and be active
            if (dto.DoctorId is null)
            {
                Add(nameof(dto.DoctorId), "Doctor in charge is required.");
            }
            else
            {
                var doctor = await _doctorRepository.GetByIdAsync(dto.DoctorId.Value);
                if (doctor is null)
                    Add(nameof(dto.DoctorId), "Selected doctor does not exist.");
                else if (doctor.Status != (int)DoctorStatus.Active)
                    Add(nameof(dto.DoctorId), "Selected doctor is not active.");
            }

            // Cabin: required, max 50, valid format, not occupied
            var cabinNo = dto.CabinNo?.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(cabinNo))
                Add(nameof(dto.CabinNo), "Cabin no is required.");
            else if (cabinNo.Length > CabinNoMaxLength)
                Add(nameof(dto.CabinNo), $"Cabin no cannot exceed {CabinNoMaxLength} characters.");
            else if (!CabinRegex.IsMatch(cabinNo))
                Add(nameof(dto.CabinNo), "Cabin no can contain only letters, digits, hyphen, slash and spaces.");
            else if (await _registryRepository.CabinHasStatusAsync(cabinNo, (int)RegistryStatus.Admitted))
                Add(nameof(dto.CabinNo), $"Cabin {cabinNo} is already occupied.");

            // Amounts
            var cabinFee = ParseAmount(dto.CabinFeePerDay, nameof(dto.CabinFeePerDay), "Cabin fee / day", required: true, Add);
            var doctorFee = ParseAmount(dto.DoctorFee, nameof(dto.DoctorFee), "Doctor fee", required: true, Add);
            var otherCharges = ParseAmount(dto.OtherCharges, nameof(dto.OtherCharges), "Other charges", required: false, Add);
            var paidAmount = ParseAmount(dto.PaidAmount, nameof(dto.PaidAmount), "Paid amount", required: true, Add);

            if (errors.Count > 0)
            {
                throw new AppValidationException(
                    errors.ToDictionary(e => e.Key, e => e.Value.ToArray()));
            }

            return new PatientRegistry
            {
                PatientId = dto.PatientId!.Value,
                DoctorId = dto.DoctorId!.Value,
                AdmitDate = admitDate.Date,
                Diagnosis = diagnosis!,
                CabinNo = cabinNo!,
                CabinFeePerDay = cabinFee,
                DoctorFee = doctorFee,
                OtherCharges = otherCharges,
                PaidAmount = paidAmount,
                Status = (int)RegistryStatus.Admitted
            };
        }

        /// <summary>
        /// Parses a money value (0 to 99,999,999.99, max 2 decimals).
        /// Empty optional values become 0.
        /// </summary>
        private static decimal ParseAmount(string? value, string field, string label, bool required, Action<string, string> add)
        {
            var text = value?.Trim();
            if (string.IsNullOrEmpty(text))
            {
                if (required) add(field, $"{label} is required.");
                return 0m;
            }

            if (!decimal.TryParse(text,
                    NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands,
                    CultureInfo.InvariantCulture, out var amount))
            {
                add(field, $"{label} must be a valid amount.");
                return 0m;
            }

            if (amount < 0)
                add(field, $"{label} cannot be negative.");
            else if (amount > MaxAmount)
                add(field, $"{label} cannot be more than {MaxAmount:N2}.");
            else if (decimal.Round(amount, 2) != amount)
                add(field, $"{label} can have at most 2 decimal places.");

            return amount;
        }

        // ---------------------------------------------------------------
        // Mapping helpers
        // ---------------------------------------------------------------
        private static PatientRegistryDto ToDto(PatientRegistry r)
        {
            var status = Enum.IsDefined(typeof(RegistryStatus), r.Status) ? (RegistryStatus?)r.Status : null;

            // Bill up to release date, or up to now while still admitted
            var bill = BuildBill(r, r.ReleaseDate ?? DateTime.Now);

            return new PatientRegistryDto
            {
                Id = r.Id,
                RegistryCode = $"H{r.Id:D4}",
                PatientId = r.PatientId,
                PatientDisplay = $"P{r.PatientId:D4} — {r.PatientName}",
                PatientName = r.PatientName ?? string.Empty,
                PatientAge = r.PatientAge,
                AdmitDate = FormatDate(r.AdmitDate),
                Diagnosis = r.Diagnosis,
                DoctorId = r.DoctorId,
                DoctorDisplay = string.IsNullOrWhiteSpace(r.DoctorSpecialization)
                    ? r.DoctorName ?? string.Empty
                    : $"{r.DoctorName} ({r.DoctorSpecialization})",
                CabinNo = r.CabinNo,
                CabinFeePerDay = r.CabinFeePerDay,
                DoctorFee = r.DoctorFee,
                OtherCharges = r.OtherCharges,
                PaidAmount = r.PaidAmount,
                TestsTotal = r.TestsTotal,
                TotalAmount = bill.TotalAmount,
                DueAmount = bill.DueAmount,
                Days = bill.Days,
                ReleaseDate = r.ReleaseDate is DateTime rd ? FormatDate(rd) : null,
                DateOfDeath = r.DateOfDeath is DateTime dod ? FormatDate(dod.Date) : null,
                ReasonOfDeath = r.ReasonOfDeath,
                Status = r.Status,
                StatusText = status?.ToString() ?? "Unknown"
            };
        }

        private static string FormatDate(DateTime value) => DateDisplay.Format(value);
    }
}
