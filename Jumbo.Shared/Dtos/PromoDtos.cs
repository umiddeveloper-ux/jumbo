namespace Jumbo.Shared.Dtos;

/// <summary>A pupil types the promo code of a teacher.</summary>
public class RedeemPromoRequest
{
    public string Code { get; set; } = string.Empty;
}

/// <summary>What the code switched on: the version and the date it is in force until.</summary>
public class RedeemPromoResponse
{
    public string Plan { get; set; } = "silver";
    public DateTime PlanUntil { get; set; }
}
