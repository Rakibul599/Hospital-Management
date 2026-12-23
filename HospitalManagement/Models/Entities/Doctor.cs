namespace HospitalManagement.Models.Entities
{
    public class Doctor
    {
        public virtual int Id { get; set; }
        public virtual string? FullName { get; set; } 
        public virtual string? Specialization { get; set; }
        public virtual int Status { get; set; }
        public virtual DateTime CreationTime { get; set; }
        public virtual DateTime? ModificationTime { get; set; }
    }
}
