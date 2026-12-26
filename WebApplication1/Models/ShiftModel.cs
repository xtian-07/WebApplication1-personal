using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace WebApplication1.Models
{
    // One shift assigned to one employee on one date.
    public class ShiftModel
    {
        [Key]
        public int ShiftId { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Choose an employee.")]
        public int EmployeeId { get; set; }

        [DataType(DataType.Date)]
        public DateOnly ShiftDate { get; set; }

        // "Opening", "Mid" or "Closing"
        [Required(ErrorMessage = "Choose a shift type.")]
        [RegularExpression("Opening|Mid|Closing", ErrorMessage = "Choose a shift type.")]
        [StringLength(20)]
        public string ShiftType { get; set; } = "Opening";

        [DataType(DataType.Time)]
        public TimeOnly StartTime { get; set; }

        [DataType(DataType.Time)]
        public TimeOnly EndTime { get; set; }

        [ForeignKey(nameof(EmployeeId))]
        public EmployeeModel? Employee { get; set; }
    }
}