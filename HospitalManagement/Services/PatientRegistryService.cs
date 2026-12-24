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
        Task<PagedResult<PatientRegistryDto>> GetPagedAsync(PageRequest request);
        Task<IEnumerable<RegistryDropdownDto>> GetAdmittedDropdownAsync();
        Task CreateAsync(PatientRegistryCreateDto dto);
        Task<ReleaseBillDto> GetReleaseBillAsync(long id, string? releaseDate);
        Task<bool> ReleaseAsync(long id, PatientRegistryReleaseDto dto);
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

        // One page of the list (paging, search, sort in SQL). ToDto adds the bill
        // (days / total / due), so the entity → DTO step stays here.
        public async Task<PagedResult<PatientRegistryDto>> GetPagedAsync(PageRequest request)
            => (await _registryRepository.GetPagedAsync(request.Normalize())).Map(ToDto);

        // Medical Tests registry dropdown: admitted registries, 4 columns only
        public Task<IEnumerable<RegistryDropdownDto>> GetAdmittedDropdownAsync()
            => _registryRepository.GetDropdownByStatusAsync((int)RegistryStatus.Admitted);

        public async Task CreateAsync(PatientRegistryCreateDto dto)
        {
            var registry = await ValidateAsync(dto);

            await _registryRepository.InsertAsync(registry);
        }

        // ---------------------------------------------------------------
        // Release
        // ---------------------------------------------------------------

        /// <summary>
        /// Bill if the patient is released at the given date (used by the Release modal).
        /// </summary>
        public async Task<ReleaseBillDto> GetReleaseBillAsync(long id, string? releaseDate)
        {
            var registry = await GetAdmittedBillInfoAsync(id);
            var release = ParseReleaseDate(releaseDate, registry.AdmitDate);
            return BuildBill(registry, release);
        }

        /// <summary>
        /// Release card payment (BR-13). With a due the payment is more than 0 and at most the due:
        /// - exactly the due: the patient is released (due becomes 0)
        /// - less than the due: partial payment, recorded now; the patient stays Admitted
        /// With no due there is no payment and the patient is released.
        /// Deceased (BR-11): the full due is required. Returns true when released.
        /// </summary>
        public async Task<bool> ReleaseAsync(long id, PatientRegistryReleaseDto dto)
        {
            var registry = await GetAdmittedBillInfoAsync(id);

            var releaseDate = ParseReleaseDate(dto.ReleaseDate, registry.AdmitDate);
            var bill = BuildBill(registry, releaseDate);

            var payment = 0m;
            if (bill.DueAmount > 0)
            {
                payment = ParseAmount(dto.PaymentAmount, nameof(dto.PaymentAmount), "Payment amount", required: true);
                if (payment <= 0)
                    throw new AppValidationException(nameof(dto.PaymentAmount), "Payment amount must be greater than 0.");
                if (payment > bill.DueAmount)
                    throw new AppValidationException(nameof(dto.PaymentAmount), $"Payment amount cannot exceed due ৳ {bill.DueAmount:N2}.");
            }

            var isFullPayment = payment == bill.DueAmount;

            // BR-11: death information only from the release card, and only with the full due
            DateTime? dateOfDeath = null;
            string? reasonOfDeath = null;
            if (dto.IsDeceased)
            {
                if (isFullPayment == false)
                    throw new AppValidationException(nameof(dto.PaymentAmount), $"Full payment (৳ {bill.DueAmount:N2}) is required when releasing as deceased.");

                dateOfDeath = ParseDateOfDeath(dto.DateOfDeath, registry.AdmitDate, releaseDate);
                reasonOfDeath = ValidateReasonOfDeath(dto.ReasonOfDeath);
            }

            // Release payment is dated on the release date; a partial payment on the day it is paid
            var paymentDate = isFullPayment ? releaseDate : DateTime.Now;

            var newStatus = dto.IsDeceased ? RegistryStatus.Deceased : RegistryStatus.Released;
            var ok = await _registryRepository.ReleaseAsync(
                id, releaseDate, (int)newStatus, payment, paymentDate,
                dateOfDeath, reasonOfDeath, (int)RegistryStatus.Admitted, isFullPayment);

            if (ok == false)
                throw new AppValidationException("request", "This patient has already been released.");

            return isFullPayment;
        }

        // Exists? Admitted? are true/false checks; then only the bill values are read
        // (admit date, fees, paid, tests total).
        private async Task<RegistryBillInfo> GetAdmittedBillInfoAsync(long id)
        {
            if (await _registryRepository.ExistsAsync(id) == false)
                throw new NotFoundException($"Patient registry with id {id} was not found.");

            if (await _registryRepository.HasStatusAsync(id, (int)RegistryStatus.Admitted) == false)
                throw new AppValidationException("request", "This patient has already been released.");

            return await _registryRepository.GetBillInfoAsync(id)
                ?? throw new NotFoundException($"Patient registry with id {id} was not found.");
        }

        /// <summary>
        /// Release date: required, yyyy-MM-ddTHH:mm, the admit day or any later date (BR-07, future allowed).
        /// </summary>
        private static DateTime ParseReleaseDate(string? value, DateTime admitDate)
        {
            const string field = nameof(PatientRegistryReleaseDto.ReleaseDate);
            var text = value?.Trim();

            if (string.IsNullOrEmpty(text))
                throw new AppValidationException(field, "Release date is required.");
            if (DateTime.TryParseExact(text, ReleaseDateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) == false)
                throw new AppValidationException(field, "Release date is not a valid date and time.");

            date = date.AddSeconds(-date.Second);   // minute precision

            if (date < admitDate)
                throw new AppValidationException(field, $"Release date cannot be before the admit date ({FormatDate(admitDate)}).");

            return date;
        }

        /// <summary>
        /// Date of death: required, yyyy-MM-dd, between admit date and release date (BR-12).
        /// </summary>
        private static DateTime ParseDateOfDeath(string? value, DateTime admitDate, DateTime releaseDate)
        {
            const string field = nameof(PatientRegistryReleaseDto.DateOfDeath);
            var text = value?.Trim();

            if (string.IsNullOrEmpty(text))
                throw new AppValidationException(field, "Date of death is required.");
            if (DateTime.TryParseExact(text, DateInputFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) == false)
                throw new AppValidationException(field, "Date of death is not a valid date.");

            if (date.Date < admitDate.Date)
                throw new AppValidationException(field, $"Date of death cannot be before the admit date ({FormatDate(admitDate.Date)}).");
            if (date.Date > releaseDate.Date)
                throw new AppValidationException(field, "Date of death cannot be after the release date.");

            return date.Date;
        }

        /// <summary>
        /// Reason of death: required, max 200, ASCII (VARCHAR column).
        /// </summary>
        private static string ValidateReasonOfDeath(string? value)
        {
            const string field = nameof(PatientRegistryReleaseDto.ReasonOfDeath);
            var reason = value?.Trim();

            if (string.IsNullOrEmpty(reason))
                throw new AppValidationException(field, "Reason of death is required.");
            if (reason.Length > ReasonOfDeathMaxLength)
                throw new AppValidationException(field, $"Reason of death cannot exceed {ReasonOfDeathMaxLength} characters.");
            if (AsciiRegex.IsMatch(reason) == false)
                throw new AppValidationException(field, "Reason of death can contain only English letters, digits and common symbols.");

            return reason;
        }

        private static ReleaseBillDto BuildBill(RegistryBillInfo r, DateTime endDate)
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

        // ---------------------------------------------------------------
        // Validation (fail-fast: cheap field checks before DB checks)
        // ---------------------------------------------------------------
        private async Task<PatientRegistry> ValidateAsync(PatientRegistryCreateDto dto)
        {
            if (dto.PatientId is not long patientId)
                throw new AppValidationException(nameof(dto.PatientId), "Patient is required.");
            if (dto.DoctorId is not int doctorId)
                throw new AppValidationException(nameof(dto.DoctorId), "Doctor in charge is required.");

            // Admit date
            var admitText = dto.AdmitDate?.Trim();
            if (string.IsNullOrEmpty(admitText))
                throw new AppValidationException(nameof(dto.AdmitDate), "Admit date is required.");
            if (DateTime.TryParseExact(admitText, DateInputFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var admitDate) == false)
                throw new AppValidationException(nameof(dto.AdmitDate), "Admit date is not a valid date.");
            if (admitDate.Date < DateTime.Today || admitDate.Date > DateTime.Today.AddDays(7))
                throw new AppValidationException(nameof(dto.AdmitDate), "Admit date must be within 1 week from today.");

            // Diagnosis
            var diagnosis = dto.Diagnosis?.Trim();
            if (string.IsNullOrEmpty(diagnosis))
                throw new AppValidationException(nameof(dto.Diagnosis), "Diagnosis / reason is required.");
            if (diagnosis.Length > DiagnosisMaxLength)
                throw new AppValidationException(nameof(dto.Diagnosis), $"Diagnosis cannot exceed {DiagnosisMaxLength} characters.");
            if (AsciiRegex.IsMatch(diagnosis) == false)
                throw new AppValidationException(nameof(dto.Diagnosis), "Diagnosis can contain only English letters, digits and common symbols.");

            // Cabin format
            var cabinNo = dto.CabinNo?.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(cabinNo))
                throw new AppValidationException(nameof(dto.CabinNo), "Cabin no is required.");
            if (cabinNo.Length > CabinNoMaxLength)
                throw new AppValidationException(nameof(dto.CabinNo), $"Cabin no cannot exceed {CabinNoMaxLength} characters.");
            if (CabinRegex.IsMatch(cabinNo) == false)
                throw new AppValidationException(nameof(dto.CabinNo), "Cabin no can contain only letters, digits, hyphen, slash and spaces.");

            // Amounts
            var cabinFee = ParseAmount(dto.CabinFeePerDay, nameof(dto.CabinFeePerDay), "Cabin fee / day", required: true);
            var doctorFee = ParseAmount(dto.DoctorFee, nameof(dto.DoctorFee), "Doctor fee", required: true);
            var otherCharges = ParseAmount(dto.OtherCharges, nameof(dto.OtherCharges), "Other charges", required: false);
            var paidAmount = ParseAmount(dto.PaidAmount, nameof(dto.PaidAmount), "Paid amount", required: true);

            //  doctor fee must be more than 0
            if (doctorFee <= 0)
                throw new AppValidationException(nameof(dto.DoctorFee), "Doctor fee must be greater than 0.");
            //  at least the doctor fee is paid at registry
            if (paidAmount < doctorFee)
                throw new AppValidationException(nameof(dto.PaidAmount), $"Paid amount must be at least the doctor fee (৳ {doctorFee:N2}).");

            // DB checks
            if (await _patientRepository.ExistsAsync(patientId) == false)
                throw new AppValidationException(nameof(dto.PatientId), "Selected patient does not exist.");
            //if (await _registryRepository.PatientHasStatusAsync(patientId, (int)RegistryStatus.Admitted))
            //    throw new AppValidationException(nameof(dto.PatientId), "This patient is already admitted.");
            //// One patient can have many registries: a released patient can be admitted again
            //if (await _registryRepository.PatientHasStatusAsync(patientId, (int)RegistryStatus.Deceased))
            //    throw new AppValidationException(nameof(dto.PatientId), "This patient is deceased.");

            if (await _registryRepository.PatientHasStatusAsync(patientId,new[] { (int)RegistryStatus.Admitted, (int)RegistryStatus.Deceased }))
            {
                throw new AppValidationException(
                    nameof(dto.PatientId),
                    "This patient cannot be admitted because they are already admitted or deceased.");
            }



            if (await _doctorRepository.ExistsAsync(doctorId) == false)
                throw new AppValidationException(nameof(dto.DoctorId), "Selected doctor does not exist.");
            if (await _doctorRepository.HasStatusAsync(doctorId, (int)DoctorStatus.Active) == false)
                throw new AppValidationException(nameof(dto.DoctorId), "Selected doctor is not active.");

            if (await _registryRepository.CabinHasStatusAsync(cabinNo, (int)RegistryStatus.Admitted))
                throw new AppValidationException(nameof(dto.CabinNo), $"Cabin {cabinNo} is already occupied.");

            return new PatientRegistry
            {
                PatientId = patientId,
                DoctorId = doctorId,
                AdmitDate = admitDate.Date,
                Diagnosis = diagnosis,
                CabinNo = cabinNo,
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
        private static decimal ParseAmount(string? value, string field, string label, bool required)
        {
            var text = value?.Trim();
            if (string.IsNullOrEmpty(text))
            {
                if (required) throw new AppValidationException(field, $"{label} is required.");
                return 0m;
            }

            if (decimal.TryParse(text,
                    NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands,
                    CultureInfo.InvariantCulture, out var amount) == false)
                throw new AppValidationException(field, $"{label} must be a valid amount.");

            if (amount < 0)
                throw new AppValidationException(field, $"{label} cannot be negative.");
            if (amount > MaxAmount)
                throw new AppValidationException(field, $"{label} cannot be more than {MaxAmount:N2}.");
            if (decimal.Round(amount, 2) != amount)
                throw new AppValidationException(field, $"{label} can have at most 2 decimal places.");

            return amount;
        }

        // ---------------------------------------------------------------
        // Mapping helpers
        // ---------------------------------------------------------------
        private static PatientRegistryDto ToDto(PatientRegistry r)
        {
            var status = Enum.IsDefined(typeof(RegistryStatus), r.Status) ? (RegistryStatus?)r.Status : null;

            // Bill up to release date, or up to now while still admitted
            var bill = BuildBill(new RegistryBillInfo
            {
                AdmitDate = r.AdmitDate,
                CabinFeePerDay = r.CabinFeePerDay,
                DoctorFee = r.DoctorFee,
                OtherCharges = r.OtherCharges,
                PaidAmount = r.PaidAmount,
                TestsTotal = r.TestsTotal
            }, r.ReleaseDate ?? DateTime.Now);

            return new PatientRegistryDto
            {
                Id = r.Id,
                RegistryCode = r.RegistryCode ?? $"H{r.SerialId}",
                PatientId = r.PatientId,
                PatientDisplay = r.PatientDisplay ?? r.PatientName ?? string.Empty,
                PatientName = r.PatientName ?? string.Empty,
                PatientAge = r.PatientAge,
                AdmitDate = FormatDate(r.AdmitDate),
                AdmitDateValue = r.AdmitDate.ToString(DateInputFormat, CultureInfo.InvariantCulture),
                Diagnosis = r.Diagnosis,
                DoctorId = r.DoctorId,
                DoctorDisplay = r.DoctorDisplay ?? r.DoctorName ?? string.Empty,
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
