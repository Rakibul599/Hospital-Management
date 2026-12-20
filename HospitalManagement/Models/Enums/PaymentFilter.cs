namespace HospitalManagement.Models.Enums
{
    /// <summary>
    /// "Payment" filter of the Patient Report.
    /// </summary>
    public enum PaymentFilter
    {
        Paid = 10,  // due is 0
        Due = 20    // due is more than 0
    }
}
