namespace HospitalManagement.Models.DTOs
{
    /// <summary>
    /// One row of the Medical Test Records table.
    /// </summary>
    public class MedicalTestDto
    {
        public long Id { get; set; }
        public string? TestCode { get; set; }      // e.g. T0001
        public long RegistryId { get; set; }
        public string? RegistryCode { get; set; }  // e.g. H0001
        public string? PatientName { get; set; }
        public int TestId { get; set; }
        public string? TestName { get; set; } 
        public string? TestDate { get; set; }       // e.g. 11 Dec 2026
        public decimal TestAmount { get; set; }
        public string? ResultRemarks { get; set; }
    }
}
