namespace HospitalManagement.Models.DTOs
{
    /// <summary>
    /// Input from the Release modal. Validated in PatientRegistryService.
    /// </summary>
    public class PatientRegistryReleaseDto
    {
        public string? ReleaseDate { get; set; }      // yyyy-MM-ddTHH:mm
        public bool IsDeceased { get; set; }
        public string? DateOfDeath { get; set; }      // yyyy-MM-dd, required when IsDeceased
        public string? ReasonOfDeath { get; set; }    // required when IsDeceased
        public string? PaymentAmount { get; set; }
    }

    /// <summary>
    /// Bill for a registry if released at a given date (shown in the Release modal).
    /// </summary>
    public class ReleaseBillDto
    {
        public int Days { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal DueAmount { get; set; }
    }
}
