using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace WebApplication1.Models
{
    public class LeaveRequestModel
    {
        [Key]
        public int LeaveRequestId { get; set; }
        public string TypeofLeave { get; set; } = string.Empty;
        [Required(ErrorMessage = "Select a Date of Start")]
        [DataType(DataType.Date)]
        public DateOnly? DateofStartLeave { get; set; }
        [Required(ErrorMessage = "Select a Date of End")]
        [DataType(DataType.Date)]
        public DateOnly? DateofEndLeave { get; set; }

        public string Status { get; set; } = "Pending";

        public int EmployeeId { get; set; }

        [ForeignKey(nameof(EmployeeId))]
        public EmployeeModel? Employee { get; set; }
    }
}
