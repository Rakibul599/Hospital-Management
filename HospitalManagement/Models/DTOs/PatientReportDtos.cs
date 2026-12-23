namespace HospitalManagement.Models.DTOs
{
    /// <summary>
    /// Report filter from the query string. All values come as text so
    /// PatientReportService can validate them and return a message per field.
    /// </summary>
    public class PatientReportFilterDto
    {
        public string? FromDate { get; set; }    // yyyy-MM-dd, on admit date
        public string? ToDate { get; set; }      // yyyy-MM-dd, on admit date
        public string? Status { get; set; }      // RegistryStatus value, empty = all
        public string? Payment { get; set; }     // PaymentFilter value, empty = all
    }

    public class PatientReportDto
    {
        public PatientReportSummaryDto Summary { get; set; } = new();
        // One page of rows (server-side DataTable); Summary covers all records, GrandTotal the whole filtered report
        public PagedResult<PatientReportRowDto> Rows { get; set; } = new();
        public PatientReportTotalDto GrandTotal { get; set; } = new();
    }

    /// <summary>The cards at the top of the report: all records, filters do not change them.</summary>
    public class PatientReportSummaryDto
    {
        public int TotalPatients { get; set; }
        public int CurrentlyAdmitted { get; set; }
        public int Deceased { get; set; }
        public decimal TotalBilled { get; set; }
        public decimal TotalPaid { get; set; }
        public decimal TotalDue { get; set; }
    }

    /// <summary>The "Grand Total" row at the bottom of the table.</summary>
    public class PatientReportTotalDto
    {
        public int Records { get; set; }
        public int Tests { get; set; }
        public decimal TestTotal { get; set; }
        public decimal TotalBill { get; set; }
        public decimal Paid { get; set; }
        public decimal Due { get; set; }
    }

    public class PatientReportRowDto
    {
        public long RegistryId { get; set; }
        public string? RegistryCode { get; set; }   // H0001
        public string? PatientCode { get; set; }    // P0001
        public string? PatientName { get; set; } 
        public int Age { get; set; }
        public string? Gender { get; set; } 
        public string? Diagnosis { get; set; } 
        public string? DoctorDisplay { get; set; } // Dr. M. Rahman (Cardiology)
        public string? CabinNo { get; set; } 
        public string? AdmitDate { get; set; } 
        public string? ReleaseDate { get; set; }
        public int Status { get; set; }
        public string? StatusText { get; set; } 
        public int TestCount { get; set; }
        public decimal TestTotal { get; set; }
        public decimal TotalBill { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal DueAmount { get; set; }
    }
}

namespace HospitalManagement.Models.DTOs
{
    /// <summary>Full report of one registry (the Details page).</summary>
    public class PatientDetailDto
    {
        // Registry
        public long RegistryId { get; set; }
        public string RegistryCode { get; set; } = string.Empty;   // H0001
        public int Status { get; set; }
        public string StatusText { get; set; } = string.Empty;

        // Patient
        public string PatientCode { get; set; } = string.Empty;    // P0001
        public string PatientName { get; set; } = string.Empty;
        public int Age { get; set; }
        public string Gender { get; set; } = string.Empty;
        public string? BloodGroup { get; set; }
        public string? Phone { get; set; }
        public string? Address { get; set; }
        public string? EmergencyContract { get; set; }

        // Admission
        public string Diagnosis { get; set; } = string.Empty;
        public string DoctorDisplay { get; set; } = string.Empty;  // Dr. M. Rahman (Cardiology)
        public string CabinNo { get; set; } = string.Empty;
        public decimal CabinFeePerDay { get; set; }
        public string AdmitDate { get; set; } = string.Empty;
        public string? ReleaseDate { get; set; }                   // null = still admitted
        public int Days { get; set; }
        public string? DateOfDeath { get; set; }
        public string? ReasonOfDeath { get; set; }

        // Tests
        public IEnumerable<PatientDetailTestDto> Tests { get; set; } = [];
        public int TestCount { get; set; }
        public decimal TestTotal { get; set; }

        // Bill
        public decimal CabinTotal { get; set; }
        public decimal DoctorFee { get; set; }
        public decimal OtherCharges { get; set; }
        public decimal TotalBill { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal DueAmount { get; set; }
    }

    public class PatientDetailTestDto
    {
        public string TestCode { get; set; } = string.Empty;       // T0001
        public string TestName { get; set; } = string.Empty;
        public string TestDate { get; set; } = string.Empty;
        public string? ResultRemarks { get; set; }
        public decimal TestAmount { get; set; }
    }
}
