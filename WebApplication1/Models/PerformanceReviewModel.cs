using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace WebApplication1.Models
{
    public class PerformanceReviewModel
    {
        [Key]
        public int ReviewId { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Choose an employee.")]
        public int EmployeeId { get; set; }

        [Range(1, 5, ErrorMessage = "Choose a rating from 1 to 5.")]
        public int Rating { get; set; }

        [StringLength(2000, ErrorMessage = "Keep comments under 2,000 characters.")]
        public string? Review { get; set; }

        public bool Acknowledged { get; set; }

        [ForeignKey(nameof(EmployeeId))]
        public EmployeeModel? Employee { get; set; }

        public DateTime? CreatedAt { get; set; }
    }
}
