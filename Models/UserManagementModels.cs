using System.ComponentModel.DataAnnotations;

namespace Recipts_Verification.Models;

public class UserListItem
{
    public int UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public string Role { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public bool MustChangePassword { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class UserFormModel
{
    public int UserId { get; set; }

    [Required]
    [StringLength(100)]
    [Display(Name = "User Name")]
    public string UserName { get; set; } = string.Empty;

    [StringLength(150)]
    [Display(Name = "Display Name")]
    public string? DisplayName { get; set; }

    [Required]
    [Display(Name = "Role")]
    public string Role { get; set; } = "Audit";

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;

    [Display(Name = "Must Change Password")]
    public bool MustChangePassword { get; set; } = true;

    [DataType(DataType.Password)]
    [StringLength(100, MinimumLength = 4)]
    [Display(Name = "Password")]
    public string? Password { get; set; }

    [DataType(DataType.Password)]
    [Display(Name = "Confirm Password")]
    [Compare(nameof(Password), ErrorMessage = "Password and confirmation do not match.")]
    public string? ConfirmPassword { get; set; }

    public DateTime? LastLoginAt { get; set; }
    public DateTime CreatedAt { get; set; }
}
