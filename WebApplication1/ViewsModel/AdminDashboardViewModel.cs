using WebApplication1.Models;

namespace WebApplication1.ViewsModel
{
    public class AdminDashboardViewModel
    {
        public string AdminName { get; set; } = string.Empty;

        public int PendingRequests { get; set; }
        public int OnLeaveToday { get; set; }

        public List<LeaveRequestModel> PendingLeaveRequests { get; set; } = new();
        public List<LeaveRequestModel> EmployeesOnLeaveToday { get; set; } = new();
        public List<ShiftModel> ThisWeeksShifts { get; set; } = new();
        public List<DateOnly> Days { get; set; } = new();
        public List<AdminDashboardEmployeeViewModel> TopEmployees { get; set; } = new();
    }

    public class AdminDashboardEmployeeViewModel
    {
        public string Name { get; set; } = string.Empty;
        public double? AverageScore { get; set; }
    }
}