namespace HospitalManagement.Models.DTOs
{
    /// <summary>
    /// Input from the "Add Patient Registry (Admission)" form.
    /// Dates and amounts come as text so PatientRegistryService can validate them
    /// and return a clear message for each field.
    /// </summary>
    public class PatientRegistryCreateDto
    {
        public long? PatientId { get; set; }
        public string? AdmitDate { get; set; }        // yyyy-MM-dd
        public string? Diagnosis { get; set; }
        public int? DoctorId { get; set; }
        public string? CabinNo { get; set; }
        public string? CabinFeePerDay { get; set; }
        public string? DoctorFee { get; set; }
        public string? OtherCharges { get; set; }
        public string? PaidAmount { get; set; }
    }
}
