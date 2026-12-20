namespace HospitalManagement.Models.Entities
{
    public class Doctor
    {
        public int Id { get; set; }
        public string? FullName { get; set; } 
        public string? Specialization { get; set; }
        public int Status { get; set; }
        public DateTime CreationTime { get; set; }
        public DateTime? ModificationTime { get; set; }

        // Read-only value filled by the grouped query (not a column)
        public string? GroupName { get; set; }
    }
}
