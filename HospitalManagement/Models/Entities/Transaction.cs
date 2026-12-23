namespace HospitalManagement.Models.Entities
{
    public class Transaction
    {
        public virtual long Id { get; set; }
        public virtual long RegistryId { get; set; }
        public virtual decimal Amount { get; set; }
        public virtual DateTime PaymentDate { get; set; }
    }
}
