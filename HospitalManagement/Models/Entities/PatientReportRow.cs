namespace HospitalManagement.Models.Entities
{
    /// <summary>
    /// Read model for the Patient Report: one admission (PatientRegistry row)
    /// joined with its patient, doctor and medical test totals.
    /// TotalBill and DueAmount are calculated in the SQL query.
    /// </summary>
    public class PatientReportRow
    {
        public long RegistryId { get; set; }
        public long PatientId { get; set; }
        public string PatientName { get; set; } = string.Empty;
        public int Age { get; set; }
        public int Gender { get; set; }
        public string Diagnosis { get; set; } = string.Empty;
        public string DoctorName { get; set; } = string.Empty;
        public string? DoctorSpecialization { get; set; }
        public string CabinNo { get; set; } = string.Empty;
        public DateTime AdmitDate { get; set; }
        public DateTime? ReleaseDate { get; set; }
        public int Status { get; set; }
        public decimal CabinFeePerDay { get; set; }
        public decimal DoctorFee { get; set; }
        public decimal OtherCharges { get; set; }
        public decimal PaidAmount { get; set; }
        public int TestCount { get; set; }
        public decimal TestTotal { get; set; }
        public decimal TotalBill { get; set; }
        public decimal DueAmount { get; set; }
    }

    /// <summary>
    /// Summary cards and grand total of the Patient Report, calculated in SQL
    /// over the same filtered rows.
    /// </summary>
    public class PatientReportTotals
    {
        public int Records { get; set; }
        public int TotalPatients { get; set; }
        public int CurrentlyAdmitted { get; set; }
        public int Deceased { get; set; }
        public int Tests { get; set; }
        public decimal TestTotal { get; set; }
        public decimal TotalBill { get; set; }
        public decimal Paid { get; set; }
        public decimal Due { get; set; }
    }
}

namespace HospitalManagement.Models.Entities
{
    /// <summary>
    /// Read model for the Patient Details report: one admission with its patient,
    /// doctor and the bill (Days, CabinTotal, TotalBill, DueAmount calculated in SQL).
    /// </summary>
    public class PatientDetailRow
    {
        public long RegistryId { get; set; }
        public long PatientId { get; set; }
        public string PatientName { get; set; } = string.Empty;
        public int Age { get; set; }
        public int Gender { get; set; }
        public int? BloodGroup { get; set; }
        public string? Phone { get; set; }
        public string? Address { get; set; }
        public string? EmergencyContract { get; set; }
        public string Diagnosis { get; set; } = string.Empty;
        public string DoctorName { get; set; } = string.Empty;
        public string? DoctorSpecialization { get; set; }
        public string CabinNo { get; set; } = string.Empty;
        public decimal CabinFeePerDay { get; set; }
        public decimal DoctorFee { get; set; }
        public decimal OtherCharges { get; set; }
        public decimal PaidAmount { get; set; }
        public DateTime AdmitDate { get; set; }
        public DateTime? ReleaseDate { get; set; }
        public int Status { get; set; }
        public DateTime? DateOfDeath { get; set; }
        public string? ReasonOfDeath { get; set; }
        public int Days { get; set; }
        public int TestCount { get; set; }
        public decimal TestTotal { get; set; }
        public decimal CabinTotal { get; set; }
        public decimal TotalBill { get; set; }
        public decimal DueAmount { get; set; }
    }
}
