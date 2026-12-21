namespace HospitalManagement.Models.DTOs
{
    /// <summary>
    /// Only what the release bill needs from one registry (filled by
    /// IQuery + SetResultTransformer, so the names match the SQL aliases).
    /// </summary>
    public class RegistryBillInfo
    {
        public DateTime AdmitDate { get; set; }
        public decimal CabinFeePerDay { get; set; }
        public decimal DoctorFee { get; set; }
        public decimal OtherCharges { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal TestsTotal { get; set; }      // SUM of MedicalTests.TestAmount
    }
}
