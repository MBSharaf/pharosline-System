using System.Globalization;

namespace Pharos.Application.Pitches;

/// <summary>The one wording of a catalog price that customers see.</summary>
public static class OfferPriceText
{
    public static string For(decimal amount, string currency, string billingCycle, bool english)
    {
        if (amount <= 0)
            return billingCycle switch
            {
                "Commission" => english ? "Commission on confirmed bookings only" : "عمولة على الحجز المؤكد بس",
                "Trial" => english ? "Free trial" : "تجربة مجانية",
                _ => english ? "Free" : "مجاناً"
            };

        var number = amount.ToString("N0", CultureInfo.InvariantCulture);
        return currency == "EGP" ? $"{number} {(english ? "EGP" : "جنيه")}" : $"{number} {currency}";
    }

    public static string Cycle(string billingCycle, bool english) => billingCycle switch
    {
        "Monthly" => english ? "per month" : "في الشهر",
        "SemiAnnual" => english ? "every 6 months" : "كل 6 شهور",
        "Annual" => english ? "per year" : "في السنة",
        "Seasonal" => english ? "for the season" : "للموسم كله",
        "OneTime" => english ? "one payment" : "دفعة واحدة",
        _ => ""
    };
}
