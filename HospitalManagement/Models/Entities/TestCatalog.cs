namespace HospitalManagement.Models.Entities
{
    public class TestCatalog
    {
        public virtual int Id { get; set; }
        public virtual string? TestName { get; set; } 
        public virtual decimal TestAmount { get; set; }
        public virtual string? Category { get; set; }
        public virtual int SortOrder { get; set; }
        public virtual int Status { get; set; }
        public virtual DateTime CreationTime { get; set; }
        public virtual DateTime ModificationTime { get; set; }
    }
}
