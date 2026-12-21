using System.Globalization;
using HospitalManagement.Exceptions;
using HospitalManagement.Models.DTOs;
using HospitalManagement.Models.Enums;
using HospitalManagement.Repositories;

namespace HospitalManagement.Services
{
    public interface IPatientReportService
    {
        Task<PatientReportDto> GetReportAsync(PatientReportFilterDto filter, PageRequest page);
        Task<PatientDetailDto> GetDetailAsync(long registryId);
    }

    public class PatientReportService : IPatientReportService
    {
        private const string DateInputFormat = "yyyy-MM-dd";

        private readonly IPatientReportRepository _reportRepository;

        public PatientReportService(IPatientReportRepository reportRepository)
        {
            _reportRepository = reportRepository;
        }

        public async Task<PatientReportDto> GetReportAsync(PatientReportFilterDto filter, PageRequest page)
        {
            var (fromDate, toDate, status, payment) = ValidateFilter(filter);

            // Paid / Due filter, bill, summary and grand total are all done in the SQL query
            bool? hasDue = payment switch
            {
                PaymentFilter.Paid => false,
                PaymentFilter.Due => true,
                _ => null
            };

            // The repository returns one page of rows + summary + grand total
            return await _reportRepository.GetReportAsync(
                fromDate, toDate, status, hasDue, DateTime.Now,
                (int)RegistryStatus.Admitted, (int)RegistryStatus.Deceased, page.Normalize());
        }

        /// <summary>Full report of one registry (Details page). Bill is calculated in SQL.</summary>
        public async Task<PatientDetailDto> GetDetailAsync(long registryId)
            => await _reportRepository.GetDetailAsync(registryId, DateTime.Now)
               ?? throw new NotFoundException($"Registry with id {registryId} was not found.");

        // ---------------------------------------------------------------
        // Filter validation
        // ---------------------------------------------------------------
        private static (DateTime? From, DateTime? To, int? Status, PaymentFilter? Payment) ValidateFilter(PatientReportFilterDto filter)
        {
            var errors = new Dictionary<string, List<string>>();
            void Add(string field, string message)
            {
                if (!errors.TryGetValue(field, out var list))
                    errors[field] = list = new List<string>();
                list.Add(message);
            }

            var fromDate = ParseOptionalDate(filter.FromDate, nameof(filter.FromDate), "From date", Add);
            var toDate = ParseOptionalDate(filter.ToDate, nameof(filter.ToDate), "To date", Add);

            if (fromDate is not null && toDate is not null && fromDate > toDate)
                Add(nameof(filter.ToDate), "To date cannot be before from date.");

            int? status = null;
            var statusText = filter.Status?.Trim();
            if (!string.IsNullOrEmpty(statusText))
            {
                if (int.TryParse(statusText, out var s) && Enum.IsDefined(typeof(RegistryStatus), s))
                    status = s;
                else
                    Add(nameof(filter.Status), "Invalid status selected.");
            }

            PaymentFilter? payment = null;
            var paymentText = filter.Payment?.Trim();
            if (!string.IsNullOrEmpty(paymentText))
            {
                if (int.TryParse(paymentText, out var p) && Enum.IsDefined(typeof(PaymentFilter), p))
                    payment = (PaymentFilter)p;
                else
                    Add(nameof(filter.Payment), "Invalid payment option selected.");
            }

            if (errors.Count > 0)
            {
                throw new AppValidationException(
                    errors.ToDictionary(e => e.Key, e => e.Value.ToArray()));
            }

            return (fromDate, toDate, status, payment);
        }

        private static DateTime? ParseOptionalDate(string? value, string field, string label, Action<string, string> add)
        {
            var text = value?.Trim();
            if (string.IsNullOrEmpty(text)) return null;

            if (DateTime.TryParseExact(text, DateInputFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                return date.Date;

            add(field, $"{label} is not a valid date.");
            return null;
        }
    }
}
