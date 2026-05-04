using System.Linq;
using System.Web.Mvc;
using TaskManagementSystem.Data;
using TaskManagementSystem.Helpers;
using TaskManagementSystem.Models;

namespace TaskManagementSystem.Controllers
{
    [AuthorizeUser]
    public class ProjectController : Controller
    {
        private readonly ApplicationDbContext db = new ApplicationDbContext();

        // GET: /Project
        public ActionResult Index()
        {
            var projects = db.Projects
                             .Include("Creator")
                             .OrderByDescending(p => p.CreatedAt)
                             .ToList();

            // Set Board link to most recent project (if any)
            if (projects.Any() && Session["LastProjectId"] == null)
                Session["LastProjectId"] = projects.First().ProjectId;

            return View(projects);
        }

        // GET: /Project/Create
        public ActionResult Create() => View();

        // POST: /Project/Create
        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult Create(Project model)
        {
            if (!ModelState.IsValid) return View(model);

            model.CreatedBy = SessionHelper.GetUserId(Session);
            db.Projects.Add(model);
            db.SaveChanges();

            Session["LastProjectId"] = model.ProjectId;
            LogActivity($"Created project '{model.Name}'");
            TempData["Success"] = "Project created!";
            return RedirectToAction("Index");
        }

        // GET: /Project/Details/5  — Kanban Board
        public ActionResult Details(int id)
        {
            var project = db.Projects
                            .Include("Creator")
                            .Include("Tasks.AssignedUser")
                            .Include("Tasks.Creator")
                            .FirstOrDefault(p => p.ProjectId == id);

            if (project == null) return HttpNotFound();

            // Remember last visited board for sidebar Board link
            Session["LastProjectId"] = id;

            var vm = new KanbanViewModel
            {
                Project = project,
                TodoTasks = project.Tasks.Where(t => t.Status == "Todo").ToList(),
                InProgressTasks = project.Tasks.Where(t => t.Status == "InProgress").ToList(),
                DoneTasks = project.Tasks.Where(t => t.Status == "Done").ToList()
            };

            return View(vm);
        }

        // GET: /Project/Edit/5
        [AuthorizeUser(Role = "Admin")]
        public ActionResult Edit(int id)
        {
            var project = db.Projects.Find(id);
            if (project == null) return HttpNotFound();
            return View(project);
        }

        // POST: /Project/Edit/5
        [HttpPost, ValidateAntiForgeryToken, AuthorizeUser(Role = "Admin")]
        public ActionResult Edit(Project model)
        {
            if (!ModelState.IsValid) return View(model);

            var project = db.Projects.Find(model.ProjectId);
            project.Name = model.Name;
            project.Description = model.Description;
            db.SaveChanges();

            LogActivity($"Updated project '{model.Name}'");
            TempData["Success"] = "Project updated.";
            return RedirectToAction("Index");
        }

        // POST: /Project/Delete/5
        [HttpPost, ValidateAntiForgeryToken, AuthorizeUser(Role = "Admin")]
        public ActionResult Delete(int id)
        {
            var project = db.Projects.Find(id);
            if (project == null) return HttpNotFound();

            // Clear last project if it was this one
            if (Session["LastProjectId"]?.ToString() == id.ToString())
                Session.Remove("LastProjectId");

            string name = project.Name;
            db.Projects.Remove(project);
            db.SaveChanges();

            LogActivity($"Deleted project '{name}'");
            TempData["Success"] = "Project deleted.";
            return RedirectToAction("Index");
        }

        private void LogActivity(string action)
        {
            db.ActivityLogs.Add(new ActivityLog
            {
                UserId = SessionHelper.GetUserId(Session),
                Action = $"{SessionHelper.GetUserName(Session)} — {action}"
            });
            db.SaveChanges();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}