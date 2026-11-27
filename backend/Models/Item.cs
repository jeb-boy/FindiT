namespace FindIt.Api.Models;

public enum ItemType { Lost, Found }
public enum ItemStatus { Pending, Approved, Rejected, Claimed, Returned, Archived }

public class Item
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public ItemType Type { get; set; }
    public ItemStatus Status { get; set; } = ItemStatus.Pending;
    public string Location { get; set; } = "";
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public DateTime DateOccurred { get; set; }
    public string? ImageUrl { get; set; }
    public int CategoryId { get; set; }
    public Category? Category { get; set; }
    public int? ReporterId { get; set; }
    public AppUser? Reporter { get; set; }
    public string ReporterName { get; set; } = "";
    public string ReporterEmail { get; set; } = "";
    public string? ContactInfo { get; set; }
    public string? QrCode { get; set; }
    public DateTime? QrGeneratedAt { get; set; }
    public bool QrUsed { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public ICollection<Claim> Claims { get; set; } = new List<Claim>();
}
