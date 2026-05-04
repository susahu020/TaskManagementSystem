using System;
using System.Linq;
using System.Web.Mvc;
using TaskManagementSystem.Data;
using TaskManagementSystem.Helpers;
using TaskManagementSystem.Models;

namespace TaskManagementSystem.Controllers
{
    [AuthorizeUser]
    public class DashboardController : Controller
    {
        private readonly ApplicationDbContext db = new ApplicationDbContext();
        private const int ActivityPageSize = 10;

        public ActionResult Index(int activityPage = 1)
        {
            int userId = SessionHelper.GetUserId(Session);
            bool isAdmin = SessionHelper.IsAdmin(Session);

            // Admins see everything; members see only their tasks
            var tasksQuery = isAdmin
                ? db.Tasks.AsQueryable()
                : db.Tasks.Where(t => t.AssignedTo == userId || t.CreatedBy == userId);

            var vm = new DashboardViewModel
            {
                TotalProjects = isAdmin
                    ? db.Projects.Count()
                    : db.Projects.Count(),          // Members see all projects count
                TotalTasks = tasksQuery.Count(),
                TodoCount = tasksQuery.Count(t => t.Status == "Todo"),
                InProgressCount = tasksQuery.Count(t => t.Status == "InProgress"),
                DoneCount = tasksQuery.Count(t => t.Status == "Done"),
                OverdueCount = tasksQuery.Count(t => t.DueDate < DateTime.Now && t.Status != "Done"),

                // Eager load Project + AssignedUser for Recent Tasks
                RecentTasks = tasksQuery
                    .OrderByDescending(t => t.CreatedAt)
                    .Take(5)
                    .ToList(),

                ActivityPage = activityPage
            };

            // Recent Activity — ADMIN ONLY with pagination
            if (isAdmin)
            {
                int totalLogs = db.ActivityLogs.Count();
                vm.ActivityTotal = totalLogs;
                vm.ActivityPages = (int)Math.Ceiling((double)totalLogs / ActivityPageSize);

                vm.RecentActivity = db.ActivityLogs
                    .Include("User")
                    .OrderByDescending(l => l.CreatedAt)
                    .Skip((activityPage - 1) * ActivityPageSize)
                    .Take(ActivityPageSize)
                    .ToList();
            }

            return View(vm);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}