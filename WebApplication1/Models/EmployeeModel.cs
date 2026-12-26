using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Models
{
    public class EmployeeModel
    {
        [Key]
        public int EmployeeId { get; set; }

        [Required]
        public string Name { get; set; } = string.Empty;

        public string Address { get; set; } = string.Empty;

        [EmailAddress]
        public string? Email { get; set; }

        [Required]
        [RegularExpression("^09[0-9]{9}$", ErrorMessage = "Enter an 11-digit Philippine cellphone number starting with 09.")]
        public string ContactNumber { get; set; } = string.Empty;

        [Required]
        [RegularExpression("^(Barista|Admin/Manager)$", ErrorMessage = "Choose Barista or Admin/Manager.")]
        public string Position { get; set; } = string.Empty;

        //links user to employee
        public string? UserId { get; set; }
        public IdentityUser? User { get; set; }

        public ICollection<LeaveRequestModel> LeaveRequests { get; set; } = new List<LeaveRequestModel>();
    }
}
