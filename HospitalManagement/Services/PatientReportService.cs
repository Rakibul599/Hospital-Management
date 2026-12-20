using System.Globalization;
using HospitalManagement.Exceptions;
using HospitalManagement.Models.DTOs;
using HospitalManagement.Models.Entities;
using HospitalManagement.Models.Enums;
using HospitalManagement.Repositories;

namespace HospitalManagement.Services
{
    public interface IPatientReportService
    {
        Task<PatientReportDto> GetReportAsync(PatientReportFilterDto filter);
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

        public async Task<PatientReportDto> GetReportAsync(PatientReportFilterDto filter)
        {
            var (fromDate, toDate, status, payment) = ValidateFilter(filter);

            // Paid / Due filter, bill, summary and grand total are all done in the SQL query
            bool? hasDue = payment switch
            {
                PaymentFilter.Paid => false,
                PaymentFilter.Due => true,
                _ => null
            };

            var (rows, totals) = await _reportRepository.GetReportAsync(
                fromDate, toDate, status, hasDue, DateTime.Now,
                (int)RegistryStatus.Admitted, (int)RegistryStatus.Deceased);

            var rowDtos = new List<PatientReportRowDto>();
            foreach (var row in rows)
            {
                rowDtos.Add(ToRowDto(row));
            }

            return new PatientReportDto
            {
                Rows = rowDtos,
                Summary = new PatientReportSummaryDto
                {
                    TotalPatients = totals.TotalPatients,
                    CurrentlyAdmitted = totals.CurrentlyAdmitted,
                    Deceased = totals.Deceased,
                    TotalBilled = totals.TotalBill,
                    TotalPaid = totals.Paid,
                    TotalDue = totals.Due
                },
                GrandTotal = new PatientReportTotalDto
                {
                    Records = totals.Records,
                    Tests = totals.Tests,
                    TestTotal = totals.TestTotal,
                    TotalBill = totals.TotalBill,
                    Paid = totals.Paid,
                    Due = totals.Due
                }
            };
        }

        /// <summary>Full report of one registry (Details page). Bill is calculated in SQL.</summary>
        public async Task<PatientDetailDto> GetDetailAsync(long registryId)
        {
            var (header, tests) = await _reportRepository.GetDetailAsync(registryId, DateTime.Now);
            if (header is null)
                throw new NotFoundException($"Registry with id {registryId} was not found.");

            var testDtos = new List<PatientDetailTestDto>();
            foreach (var t in tests)
            {
                testDtos.Add(new PatientDetailTestDto
                {
                    TestCode = $"T{t.Id:D4}",
                    TestName = t.TestName ?? string.Empty,
                    TestDate = DateDisplay.Format(t.TestDate),
                    ResultRemarks = t.ResultRemarks,
                    TestAmount = t.TestAmount
                });
            }

            var h = header;
            return new PatientDetailDto
            {
                RegistryId = h.RegistryId,
                RegistryCode = $"H{h.RegistryId:D4}",
                Status = h.Status,
                StatusText = Enum.IsDefined(typeof(RegistryStatus), h.Status)
                    ? ((RegistryStatus)h.Status).ToString()
                    : "Unknown",

                PatientCode = $"P{h.PatientId:D4}",
                PatientName = h.PatientName,
                Age = h.Age,
                Gender = Enum.IsDefined(typeof(Gender), h.Gender) ? ((Gender)h.Gender).ToString() : string.Empty,
                BloodGroup = h.BloodGroup is int bg && Enum.IsDefined(typeof(BloodGroup), bg)
                    ? ((BloodGroup)bg).ToDisplay()
                    : null,
                Phone = h.Phone,
                Address = h.Address,
                EmergencyContract = h.EmergencyContract,

                Diagnosis = h.Diagnosis,
                DoctorDisplay = string.IsNullOrWhiteSpace(h.DoctorSpecialization)
                    ? h.DoctorName
                    : $"{h.DoctorName} ({h.DoctorSpecialization})",
                CabinNo = h.CabinNo,
                CabinFeePerDay = h.CabinFeePerDay,
                AdmitDate = DateDisplay.Format(h.AdmitDate),
                ReleaseDate = h.ReleaseDate is DateTime rd ? DateDisplay.Format(rd) : null,
                Days = h.Days,
                DateOfDeath = h.DateOfDeath is DateTime dd ? DateDisplay.Format(dd.Date) : null,
                ReasonOfDeath = h.ReasonOfDeath,

                Tests = testDtos,
                TestCount = h.TestCount,
                TestTotal = h.TestTotal,

                CabinTotal = h.CabinTotal,
                DoctorFee = h.DoctorFee,
                OtherCharges = h.OtherCharges,
                TotalBill = h.TotalBill,
                PaidAmount = h.PaidAmount,
                DueAmount = h.DueAmount
            };
        }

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

        // ---------------------------------------------------------------
        // Mapping
        // ---------------------------------------------------------------
        private static PatientReportRowDto ToRowDto(PatientReportRow r)
        {
            return new PatientReportRowDto
            {
                RegistryId = r.RegistryId,
                RegistryCode = $"H{r.RegistryId:D4}",
                PatientCode = $"P{r.PatientId:D4}",
                PatientName = r.PatientName,
                Age = r.Age,
                Gender = Enum.IsDefined(typeof(Gender), r.Gender) ? ((Gender)r.Gender).ToString() : string.Empty,
                Diagnosis = r.Diagnosis,
                DoctorDisplay = string.IsNullOrWhiteSpace(r.DoctorSpecialization)
                    ? r.DoctorName
                    : $"{r.DoctorName} ({r.DoctorSpecialization})",
                CabinNo = r.CabinNo,
                AdmitDate = DateDisplay.Format(r.AdmitDate),
                ReleaseDate = r.ReleaseDate is DateTime rd ? DateDisplay.Format(rd) : null,
                Status = r.Status,
                StatusText = Enum.IsDefined(typeof(RegistryStatus), r.Status)
                    ? ((RegistryStatus)r.Status).ToString()
                    : "Unknown",
                TestCount = r.TestCount,
                TestTotal = r.TestTotal,
                TotalBill = r.TotalBill,
                PaidAmount = r.PaidAmount,
                DueAmount = r.DueAmount
            };
        }
    }
}
