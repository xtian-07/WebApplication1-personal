using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Dto
{
    public class LeaveRequestDto
    {
        public string TypeofLeave { get; set; } = string.Empty;

        [Required(ErrorMessage ="Select a Date of Start")]
        public DateOnly? DateofStart { get; set; }
        [Required(ErrorMessage = "Select a Date of End")]
        public DateOnly? DateofEnd { get; set; }

        public string Status { get; set; } = "Pending";

        public int EmployeeId { get; set; }
    }
}
