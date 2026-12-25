using System.Globalization;

namespace HospitalManagement.Services
{
    /// <summary>
    /// One place for the bill rules, used by Patient Registry and Patient Report
    /// so both always show the same numbers.
    /// </summary>
    public static class BillingCalculator
    {
        /// <summary>
        /// Days stayed: every calendar day from the admit date to the end date (release date,
        /// or now), both included, at least 1. 23 Dec to 25 Dec = 3 days; same day = 1 day.
        /// </summary>
        public static int CalculateDays(DateTime admitDate, DateTime endDate) =>
            Math.Max(1, (endDate.Date - admitDate.Date).Days + 1);

        /// <summary>Cabin fee x days + doctor fee + other charges + medical tests.</summary>
        public static decimal CalculateTotal(decimal cabinFeePerDay, int days, decimal doctorFee,
            decimal otherCharges, decimal testsTotal) =>
            cabinFeePerDay * days + doctorFee + otherCharges + testsTotal;

        /// <summary>Total - paid, never below 0.</summary>
        public static decimal CalculateDue(decimal total, decimal paid) =>
            Math.Max(0, total - paid);
    }

    public static class DateDisplay
    {
        /// <summary>"11 Dec 2026", or "08 Dec 2026, 18:30" when a time is stored.</summary>
        public static string Format(DateTime value) =>
            value.TimeOfDay == TimeSpan.Zero
                ? value.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)
                : value.ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture);
    }
}
