namespace HospitalManagement.Models.DTOs
{
    /// <summary>
    /// Only what the Patient Registry dropdown shows: "P0001 — Rakib (25y)".
    /// </summary>
    public class PatientDropdownDto
    {
        public long Id { get; set; }
        public long SerialId { get; set; }
        public string PatientCode { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public int Age { get; set; }
    }
}
