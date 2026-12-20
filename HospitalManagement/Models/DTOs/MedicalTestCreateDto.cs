namespace HospitalManagement.Models.DTOs
{
    /// <summary>
    /// Input from the "Add Medical Test Record" form. Validated in MedicalTestService.
    /// The test amount is not taken from the client: it is read from TestCatalog.
    /// </summary>
    public class MedicalTestCreateDto
    {
        public long? RegistryId { get; set; }
        public int? TestId { get; set; }
        public string? TestDate { get; set; }        // yyyy-MM-dd
        public string? ResultRemarks { get; set; }
    }
}
