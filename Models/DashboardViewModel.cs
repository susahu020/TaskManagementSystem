using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace TaskManagementSystem.Models
{
    public class DashboardViewModel
    {
        public int TotalProjects { get; set; }
        public int TotalTasks { get; set; }
        public int TodoCount { get; set; }
        public int InProgressCount { get; set; }
        public int DoneCount { get; set; }
        public int OverdueCount { get; set; }

        public List<TaskItem> RecentTasks { get; set; }
        // Only populated for Admin
        public List<ActivityLog> RecentActivity { get; set; }
        public int ActivityPage { get; set; } = 1;
        public int ActivityTotal { get; set; }
        public int ActivityPages { get; set; }
    }
}