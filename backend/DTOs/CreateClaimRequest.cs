using System.ComponentModel.DataAnnotations;

namespace FindIt.Api.DTOs;

public class CreateClaimRequest
{
    [Required, StringLength(100)]
    public string ClaimantName { get; set; } = "";

    [Required, EmailAddress]
    public string ClaimantEmail { get; set; } = "";

    [Required, StringLength(2000, MinimumLength = 10)]
    public string ProofDescription { get; set; } = "";
}
