using HospitalManagement.Exceptions;
using HospitalManagement.Models.DTOs;
using HospitalManagement.Models.Enums;
using HospitalManagement.Repositories;
using System.Globalization;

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
        // Filter validation (fail-fast)
        // ---------------------------------------------------------------
        private static (DateTime? From, DateTime? To, int? Status, PaymentFilter? Payment) ValidateFilter(PatientReportFilterDto filter)
        {
            var fromDate = ParseOptionalDate(filter.FromDate, nameof(filter.FromDate), "From date");
            var toDate = ParseOptionalDate(filter.ToDate, nameof(filter.ToDate), "To date");

            if (fromDate is not null && toDate is not null && fromDate > toDate)
                throw new AppValidationException(nameof(filter.ToDate), "To date cannot be before from date.");

            int? status = null;
            var statusText = filter.Status?.Trim();
            if (string.IsNullOrEmpty(statusText) == false)
            {
                if (int.TryParse(statusText, out var s) == false || Enum.IsDefined(typeof(RegistryStatus), s) == false)
                    throw new AppValidationException(nameof(filter.Status), "Invalid status selected.");
                status = s;
            }

            PaymentFilter? payment = null;
            var paymentText = filter.Payment?.Trim();
            if (string.IsNullOrEmpty(paymentText) == false)
            {
                if (int.TryParse(paymentText, out var p) == false || Enum.IsDefined(typeof(PaymentFilter), p) == false)
                    throw new AppValidationException(nameof(filter.Payment), "Invalid payment option selected.");
                payment = (PaymentFilter)p;
            }

            return (fromDate, toDate, status, payment);
        }

        private static DateTime? ParseOptionalDate(string? value, string field, string label)
        {
            var text = value?.Trim();
            if (string.IsNullOrEmpty(text)) return null;

            if (DateTime.TryParseExact(text, DateInputFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) == false)
                throw new AppValidationException(field, $"{label} is not a valid date.");

            return date.Date;
        }
    }
}
