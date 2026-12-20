namespace HospitalManagement.Models.Entities
{
    public class PatientRegistry
    {
        public long Id { get; set; }
        public long PatientId { get; set; }
        public int DoctorId { get; set; }
        public DateTime AdmitDate { get; set; }
        public string? Diagnosis { get; set; } 
        public string? CabinNo { get; set; } 
        public decimal CabinFeePerDay { get; set; }
        public decimal DoctorFee { get; set; }
        public decimal OtherCharges { get; set; }
        public decimal PaidAmount { get; set; }
        public DateTime? ReleaseDate { get; set; }
        public DateTime? DateOfDeath { get; set; }
        public string? ReasonOfDeath { get; set; }
        public int Status { get; set; }
        public DateTime CreationTime { get; set; }
        public DateTime ModificationTime { get; set; }

        // Read-only values filled by JOIN queries (not columns of PatientRegistry)
        public string? PatientName { get; set; }
        public int PatientAge { get; set; }
        public decimal TestsTotal { get; set; }          // SUM of MedicalTests.TestAmount
        public string? DoctorName { get; set; }
        public string? DoctorSpecialization { get; set; }
    }
}
