using System.ComponentModel.DataAnnotations;

namespace WebApplication1.ViewsModel
{
    public class RegisterViewModel
    {
        [Required]
        public string Name { get; set;  } = string.Empty;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;
            
        [Required]
        [DataType(DataType.Password)]
        [MinLength(6)]
        public string Password { get; set; } = string.Empty;

        [Required]        
        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
        public string ConfirmPassword { get; set; } = string.Empty;
       }

}
