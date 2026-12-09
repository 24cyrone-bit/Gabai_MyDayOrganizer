using System.ComponentModel.DataAnnotations;

namespace PersonalManagement.ViewModels
{
    public class SignUpViewModel
    {
        [Required(ErrorMessage = "Enter a username.")]
        [StringLength(64, ErrorMessage = "Use at most 64 characters.")]
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = "Enter a password.")]
        [StringLength(128, MinimumLength = 8, ErrorMessage = "Use 8 to 128 characters.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
    }
}
