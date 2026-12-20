namespace HospitalManagement.Models.DTOs
{
    /// <summary>
    /// Input from the "Add Patient" form. No data annotations on purpose:
    /// all validation happens in PatientService.
    /// </summary>
    public class PatientCreateDto
    {
        public string? FullName { get; set; }
        public string? Age { get; set; }   // parsed + validated in PatientService
        public int? Gender { get; set; }
        public int? BloodGroup { get; set; }
        public string? Phone { get; set; }
        public string? Address { get; set; }
        public string? EmergencyContract { get; set; }
    }
}
