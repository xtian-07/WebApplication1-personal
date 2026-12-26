namespace WebApplication1.Models
{
    public class ScheduleViewModel
    {
        public string EmployeeName { get; set; } = string.Empty;

        public List<ShiftViewModel> Shifts { get; set; } = new();
    }

    public class ShiftViewModel
    {
        public int ShiftID { get; set; }
        public string Day { get; set; } = string.Empty;

        public string StartTime { get; set; } = string.Empty;

        public string EndTime { get; set; } = string.Empty;

        public string Status { get; set; } = string.Empty;
    }
}
