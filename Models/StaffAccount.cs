using System.ComponentModel.DataAnnotations;

namespace Nesiller.Models;

public class StaffAccount
{
    [Required, EmailAddress, StringLength(254)] public string Email { get; set; } = "";
    [Required, StringLength(128, MinimumLength=12), DataType(DataType.Password)]
    public string Password { get; set; } = "";
    [Required] public string Role { get; set; } = "Student";
}
