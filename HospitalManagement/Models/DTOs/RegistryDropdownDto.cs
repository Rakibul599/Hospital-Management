namespace HospitalManagement.Models.DTOs
{
    /// <summary>
    /// Only what the Medical Tests registry dropdown shows:
    /// "H0001 — Rakib — 20 Dec 2026 — Cardiac".
    /// </summary>
    public class RegistryDropdownDto
    {
        public long Id { get; set; }
        public string RegistryCode { get; set; } = string.Empty;
        public string PatientName { get; set; } = string.Empty;
        public string AdmitDate { get; set; } = string.Empty;
        public string Diagnosis { get; set; } = string.Empty;
    }
}
