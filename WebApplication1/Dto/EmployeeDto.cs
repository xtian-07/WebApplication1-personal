using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Dto
{
    public class EmployeeDto
    {
        public int EmployeeId { get; set; }

        [Required]
        public string Name { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [RegularExpression("^09[0-9]{9}$", ErrorMessage = "Enter an 11-digit Philippine cellphone number starting with 09.")]
        public string ContactNumber { get; set; } = string.Empty;

        [Required]
        [RegularExpression("^(Barista|Admin/Manager)$", ErrorMessage = "Choose Barista or Admin/Manager.")]
        public string Position { get; set; } = string.Empty;

        [Display(Name = "Linked User Account")]
        public string? UserId { get; set; }

        public SelectList? Users { get; set; }
    }
}
