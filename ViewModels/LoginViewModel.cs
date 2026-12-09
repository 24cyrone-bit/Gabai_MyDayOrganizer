using System.ComponentModel.DataAnnotations;

namespace PersonalManagement.ViewModels
{
    public class LoginViewModel
    {
        [Required(ErrorMessage = "Enter a username.")]
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = "Enter a password.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
    }
}
