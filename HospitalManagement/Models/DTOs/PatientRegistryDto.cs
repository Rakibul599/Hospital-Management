namespace HospitalManagement.Models.DTOs
{
    /// <summary>
    /// One row of the Patient Registry table.
    /// </summary>
    public class PatientRegistryDto
    {
        public long Id { get; set; }
        public string? RegistryCode { get; set; }   // e.g. H0001
        public long PatientId { get; set; }
        public string? PatientDisplay { get; set; } // e.g. P0001 — Abdul Karim
        public string? PatientName { get; set; } 
        public int PatientAge { get; set; }
        public string? AdmitDate { get; set; }       // e.g. 11 Dec 2026
        public string? AdmitDateValue { get; set; }  // yyyy-MM-dd, min date of the release calendar
        public string? Diagnosis { get; set; } 
        public int DoctorId { get; set; }
        public string? DoctorDisplay { get; set; }   // e.g. Dr. M. Rahman (Cardiology)
        public string? CabinNo { get; set; } 
        public decimal CabinFeePerDay { get; set; }
        public decimal DoctorFee { get; set; }
        public decimal OtherCharges { get; set; }
        public decimal TestsTotal { get; set; }                     // medical tests total
        public decimal PaidAmount { get; set; }
        public decimal TotalAmount { get; set; }                    // cabin fee x days + doctor fee + other charges + tests
        public decimal DueAmount { get; set; }                      // total - paid (never below 0)
        public int Days { get; set; }
        public string? ReleaseDate { get; set; }                    // e.g. 08 Dec 2026, 18:30
        public string? DateOfDeath { get; set; }                    // e.g. 08 Dec 2026
        public string? ReasonOfDeath { get; set; }
        public int Status { get; set; }
        public string? StatusText { get; set; } 
    }
}
