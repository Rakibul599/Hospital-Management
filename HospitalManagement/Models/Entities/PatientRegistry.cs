namespace HospitalManagement.Models.Entities
{
    public class PatientRegistry
    {
        public virtual long Id { get; set; }
        public virtual long SerialId { get; set; }
        public virtual long PatientId { get; set; }
        public virtual int DoctorId { get; set; }
        public virtual DateTime AdmitDate { get; set; }
        public virtual string? Diagnosis { get; set; } 
        public virtual string? CabinNo { get; set; } 
        public virtual decimal CabinFeePerDay { get; set; }
        public virtual decimal DoctorFee { get; set; }
        public virtual decimal OtherCharges { get; set; }
        public virtual decimal PaidAmount { get; set; }
        public virtual DateTime? ReleaseDate { get; set; }
        public virtual DateTime? DateOfDeath { get; set; }
        public virtual string? ReasonOfDeath { get; set; }
        public virtual int Status { get; set; }
        public virtual DateTime CreationTime { get; set; }
        public virtual DateTime ModificationTime { get; set; }

        // Read-only values filled by JOIN queries (not columns of PatientRegistry)
        public virtual string? RegistryCode { get; set; }
        public virtual string? PatientDisplay { get; set; }
        public virtual string? PatientName { get; set; }
        public virtual int PatientAge { get; set; }
        public virtual decimal TestsTotal { get; set; }          // SUM of MedicalTests.TestAmount
        public virtual string? DoctorDisplay { get; set; }
        public virtual string? DoctorName { get; set; }
        public virtual string? DoctorSpecialization { get; set; }
    }
}
