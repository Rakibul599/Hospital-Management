namespace HospitalManagement.Models.Entities
{
    public class MedicalTest
    {
        public virtual long Id { get; set; }
        public virtual long SerialId { get; set; }
        public virtual long RegistryId { get; set; }
        public virtual int TestId { get; set; }
        public virtual DateTime TestDate { get; set; }
        public virtual decimal TestAmount { get; set; }
        public virtual string? ResultRemarks { get; set; }
        public virtual DateTime CreationTime { get; set; }
        public virtual DateTime? ModificationTime { get; set; }

        // Read-only values filled by JOIN queries (not columns of MedicalTests)
        public virtual string? TestCode { get; set; }
        public virtual string? RegistryCode { get; set; }
        public virtual string? PatientName { get; set; }
        public virtual string? TestName { get; set; }
    }
}
