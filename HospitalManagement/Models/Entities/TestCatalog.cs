namespace HospitalManagement.Models.Entities
{
    public class TestCatalog
    {
        public int Id { get; set; }
        public string? TestName { get; set; } 
        public decimal TestAmount { get; set; }
        public string? Category { get; set; }
        public int SortOrder { get; set; }
        public int Status { get; set; }
        public DateTime CreationTime { get; set; }
        public DateTime ModificationTime { get; set; }

        // Read-only value filled by the grouped query (not a column)
        public string? GroupName { get; set; }
    }
}
