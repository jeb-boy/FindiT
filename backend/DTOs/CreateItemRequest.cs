using System.ComponentModel.DataAnnotations;
using FindIt.Api.Models;

namespace FindIt.Api.DTOs;

public class CreateItemRequest
{
    [Required, StringLength(120, MinimumLength = 2)]
    public string Title { get; set; } = "";

    [Required, StringLength(2000, MinimumLength = 5)]
    public string Description { get; set; } = "";

    public ItemType Type { get; set; }

    [Required, StringLength(160)]
    public string Location { get; set; } = "";

    public double? Latitude { get; set; }
    public double? Longitude { get; set; }

    public DateTime DateOccurred { get; set; }

    [Range(1, int.MaxValue)]
    public int CategoryId { get; set; }

    [Required, StringLength(100)]
    public string ReporterName { get; set; } = "";

    [Required, EmailAddress]
    public string ReporterEmail { get; set; } = "";

    [StringLength(200)]
    public string? ContactInfo { get; set; }

    public string? ImageUrl { get; set; }
}
