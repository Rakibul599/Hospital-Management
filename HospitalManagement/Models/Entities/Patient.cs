namespace HospitalManagement.Models.Entities
{
    public class Patient
    {
        public virtual long Id { get; set; }
        public virtual long SerialId { get; set; }
        public virtual string? FullName { get; set; }
        public virtual int Age { get; set; }
        public virtual int Gender { get; set; }
        public virtual int? BloodGroup { get; set; }
        public virtual string? Phone { get; set; }
        public virtual string? Address { get; set; }
        public virtual string? EmergencyContract { get; set; }
        public virtual DateTime CreationTime { get; set; }
        public virtual DateTime ModificationTime { get; set; }
    }
}
