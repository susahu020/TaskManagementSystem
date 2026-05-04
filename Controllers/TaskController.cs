using System;
using System.Linq;
using System.Web.Mvc;
using TaskManagementSystem.Data;
using TaskManagementSystem.Helpers;
using TaskManagementSystem.Models;

namespace TaskManagementSystem.Controllers
{
    [AuthorizeUser]
    public class TaskController : Controller
    {
        private readonly ApplicationDbContext db = new ApplicationDbContext();

        // GET: /Task
        public ActionResult Index(int? projectId, string status, string priority)
        {
            int userId = SessionHelper.GetUserId(Session);
            bool isAdmin = SessionHelper.IsAdmin(Session);

            var query = db.Tasks
                          .Include("Project")
                          .Include("AssignedUser")
                          .Include("Creator")
                          .AsQueryable();

            if (!isAdmin)
                query = query.Where(t => t.AssignedTo == userId || t.CreatedBy == userId);

            if (projectId.HasValue) query = query.Where(t => t.ProjectId == projectId);
            if (!string.IsNullOrEmpty(status)) query = query.Where(t => t.Status == status);
            if (!string.IsNullOrEmpty(priority)) query = query.Where(t => t.Priority == priority);

            ViewBag.Projects = db.Projects.OrderBy(p => p.Name).ToList();
            ViewBag.ProjectId = projectId;
            ViewBag.Status = status;
            ViewBag.Priority = priority;

            return View(query.OrderByDescending(t => t.CreatedAt).ToList());
        }

        // GET: /Task/Create?projectId=5
        public ActionResult Create(int projectId)
        {
            ViewBag.Project = db.Projects.Find(projectId);
            ViewBag.Users = new SelectList(db.Users.OrderBy(u => u.FullName).ToList(), "UserId", "FullName");
            return View(new TaskItem { ProjectId = projectId });
        }

        // POST: /Task/Create
        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult Create(TaskItem model)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.Project = db.Projects.Find(model.ProjectId);
                ViewBag.Users = new SelectList(db.Users.ToList(), "UserId", "FullName");
                return View(model);
            }

            model.CreatedBy = SessionHelper.GetUserId(Session);
            db.Tasks.Add(model);
            db.SaveChanges();

            LogActivity($"Created task '{model.Title}'");
            TempData["Success"] = "Task created!";
            return RedirectToAction("Details", "Project", new { id = model.ProjectId });
        }

        // GET: /Task/Details/5
        public ActionResult Details(int id)
        {
            var task = db.Tasks
                         .Include("Project")
                         .Include("AssignedUser")
                         .Include("Creator")
                         .Include("Comments.User")
                         .FirstOrDefault(t => t.TaskId == id);

            if (task == null) return HttpNotFound();
            return View(task);
        }

        // GET: /Task/Edit/5
        public ActionResult Edit(int id)
        {
            var task = db.Tasks
                         .Include("Project")
                         .Include("AssignedUser")
                         .FirstOrDefault(t => t.TaskId == id);

            if (task == null) return HttpNotFound();

            ViewBag.Users = new SelectList(
                db.Users.OrderBy(u => u.FullName).ToList(),
                "UserId", "FullName", task.AssignedTo);

            return View(task);
        }

        // POST: /Task/Edit/5
        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult Edit(TaskItem model)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.Users = new SelectList(db.Users.ToList(), "UserId", "FullName");
                return View(model);
            }

            var task = db.Tasks.Find(model.TaskId);
            task.Title = model.Title;
            task.Description = model.Description;
            task.Status = model.Status;
            task.Priority = model.Priority;
            task.AssignedTo = model.AssignedTo;
            task.DueDate = model.DueDate;
            db.SaveChanges();

            LogActivity($"Updated task '{task.Title}'");
            TempData["Success"] = "Task updated.";
            return RedirectToAction("Details", new { id = task.TaskId });
        }

        // POST: /Task/UpdateStatus  — AJAX (Kanban drag & drop + quick move buttons)
        // Returns doneCount so the board can update the progress bar immediately
        [HttpPost]
        public JsonResult UpdateStatus(int taskId, string status)
        {
            var task = db.Tasks.Find(taskId);
            if (task == null)
                return Json(new { success = false, message = "Task not found" });

            task.Status = status;
            db.SaveChanges();

            // Count done tasks for this project so the board can update the bar
            int doneCount = db.Tasks.Count(t => t.ProjectId == task.ProjectId && t.Status == "Done");
            int total = db.Tasks.Count(t => t.ProjectId == task.ProjectId);

            LogActivity($"Moved task '{task.Title}' to {status}");

            return Json(new { success = true, doneCount = doneCount, total = total });
        }

        // POST: /Task/AddComment
        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult AddComment(int taskId, string content)
        {
            if (!string.IsNullOrWhiteSpace(content))
            {
                db.Comments.Add(new Comment
                {
                    TaskId = taskId,
                    UserId = SessionHelper.GetUserId(Session),
                    Content = content.Trim()
                });
                db.SaveChanges();
            }
            return RedirectToAction("Details", new { id = taskId });
        }

        // POST: /Task/Delete/5
        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult Delete(int id)
        {
            var task = db.Tasks.Find(id);
            if (task == null) return HttpNotFound();

            int projectId = task.ProjectId;
            string title = task.Title;
            db.Tasks.Remove(task);
            db.SaveChanges();

            LogActivity($"Deleted task '{title}'");
            TempData["Success"] = "Task deleted.";
            return RedirectToAction("Details", "Project", new { id = projectId });
        }

        private void LogActivity(string action)
        {
            db.ActivityLogs.Add(new ActivityLog
            {
                UserId = SessionHelper.GetUserId(Session),
                Action = $"{SessionHelper.GetUserName(Session)} \u2014 {action}"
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