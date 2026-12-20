namespace HospitalManagement.Models.Entities
{
    public class MedicalTest
    {
        public long Id { get; set; }
        public long RegistryId { get; set; }
        public int TestId { get; set; }
        public DateTime TestDate { get; set; }
        public decimal TestAmount { get; set; }
        public string? ResultRemarks { get; set; }
        public DateTime CreationTime { get; set; }
        public DateTime? ModificationTime { get; set; }

        // Read-only values filled by JOIN queries (not columns of MedicalTests)
        public string? PatientName { get; set; }
        public string? TestName { get; set; }
    }
}
