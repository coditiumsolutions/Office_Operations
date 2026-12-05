using System.ComponentModel.DataAnnotations;

namespace Recipts_Verification.Models;

public class ConfigListItem
{
    public int Id { get; set; }
    public string ConfigKey { get; set; } = string.Empty;
    public string ConfigValue { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

public class ConfigFormModel
{
    public int Id { get; set; }

    [Required]
    [StringLength(100)]
    [Display(Name = "Config Key")]
    public string ConfigKey { get; set; } = string.Empty;

    [Required]
    [StringLength(500)]
    [Display(Name = "Config Value")]
    public string ConfigValue { get; set; } = string.Empty;

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;
}
