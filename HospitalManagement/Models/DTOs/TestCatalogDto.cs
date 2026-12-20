namespace HospitalManagement.Models.DTOs
{
    /// <summary>
    /// One option of the Test Name dropdown (the category is the group it sits in).
    /// </summary>
    public class TestCatalogDto
    {
        public int Id { get; set; }
        public string? TestName { get; set; }
        public decimal TestAmount { get; set; }
    }
}
