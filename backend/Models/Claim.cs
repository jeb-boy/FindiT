namespace FindIt.Api.Models;

public enum ClaimStatus { Pending, Approved, Rejected }

public class Claim
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public Item? Item { get; set; }
    public int? ClaimantId { get; set; }
    public AppUser? Claimant { get; set; }
    public string ClaimantName { get; set; } = "";
    public string ClaimantEmail { get; set; } = "";
    public string ProofDescription { get; set; } = "";
    public ClaimStatus Status { get; set; } = ClaimStatus.Pending;
    public string? AdminNotes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; set; }
}
