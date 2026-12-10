namespace Jumbo.Shared.Dtos;

/// <summary>The Admin registers a sales manager: a login of their own, no school, no lessons.</summary>
public class CreateSalesManagerRequest
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string? Phone { get; set; }
}

/// <summary>A sales manager in the list of the admin page (never carries a password or a token).</summary>
public class SalesManagerDto
{
    public int UserId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string? Phone { get; set; }

    /// <summary>How many promo codes the manager has made, and how many of them are used.</summary>
    public int CodesMade { get; set; }
    public int CodesUsed { get; set; }
}

/// <summary>A sales manager asks for new promo codes: the version (silver / gold), the period (month / year) and how many (1..20).</summary>
public class CreateManagerPromoRequest
{
    public string Plan { get; set; } = "silver";
    public string Period { get; set; } = "month";
    public int Count { get; set; } = 1;
}

/// <summary>A promo code in the list of the sales manager. Status: free | used | expired. UsedBy is the login of the pupil, nothing else.</summary>
public class ManagerPromoDto
{
    public string Code { get; set; } = string.Empty;
    public string Plan { get; set; } = "silver";
    public string Period { get; set; } = "month";
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public string Status { get; set; } = "free";
    public string? UsedBy { get; set; }
    public DateTime? RedeemedAt { get; set; }
}
