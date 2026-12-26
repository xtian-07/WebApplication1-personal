using WebApplication1.Models;

namespace WebApplication1.ViewsModel
{
    // Everything the weekly schedule page needs.
    public class ScheduleWeekViewModel
    {
        public DateOnly WeekStart { get; set; }
        public List<DateOnly> Days { get; set; } = new();
        public List<ScheduleWeekRow> Rows { get; set; } = new();
        public List<ShiftModel> Shifts { get; set; } = new();
        public bool IsAdmin { get; set; }
        public string? Position { get; set; }
        public List<string> Positions { get; set; } = new();
    }

    // One employee's row in the weekly grid.
    public class ScheduleWeekRow
    {
        public EmployeeModel Employee { get; set; } = new();
        public List<ShiftModel> Shifts { get; set; } = new();
        public List<LeaveRequestModel> Leaves { get; set; } = new();
    }
}