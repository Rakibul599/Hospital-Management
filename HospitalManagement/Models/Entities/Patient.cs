namespace HospitalManagement.Models.Entities
{
    public class Patient
    {
        public long Id { get; set; }
        public string? FullName { get; set; }
        public int Age { get; set; }
        public int Gender { get; set; }
        public int? BloodGroup { get; set; }
        public string? Phone { get; set; }
        public string? Address { get; set; }
        public string? EmergencyContract { get; set; }
        public DateTime CreationTime { get; set; }
        public DateTime ModificationTime { get; set; }
    }
}
