using System.ComponentModel.DataAnnotations;

namespace Recipts_Verification.Models;

public class LoginViewModel
{
    [Required]
    public string Module { get; set; } = AppModules.ReceiptVerification;

    [Required]
    [Display(Name = "User Name")]
    public string UserName { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Remember me")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class AppUser
{
    public int UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public string Role { get; set; } = string.Empty;
    public bool MustChangePassword { get; set; }
    public byte[] PasswordHash { get; set; } = Array.Empty<byte>();
    public byte[] PasswordSalt { get; set; } = Array.Empty<byte>();
    public string HashAlgorithm { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}
