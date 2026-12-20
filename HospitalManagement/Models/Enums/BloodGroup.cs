namespace HospitalManagement.Models.Enums
{
    public enum BloodGroup
    {
        APositive = 10,
        ANegative = 20,
        BPositive = 30,
        BNegative = 40,
        ABPositive = 50,
        ABNegative = 60,
        OPositive = 70,
        ONegative = 80
    }

    public static class BloodGroupExtensions
    {
        public static string ToDisplay(this BloodGroup bloodGroup) => bloodGroup switch
        {
            BloodGroup.APositive => "A+",
            BloodGroup.ANegative => "A-",
            BloodGroup.BPositive => "B+",
            BloodGroup.BNegative => "B-",
            BloodGroup.ABPositive => "AB+",
            BloodGroup.ABNegative => "AB-",
            BloodGroup.OPositive => "O+",
            BloodGroup.ONegative => "O-",
            _ => string.Empty
        };
    }
}
