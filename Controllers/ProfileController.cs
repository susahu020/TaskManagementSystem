using System;
using System.IO;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using TaskManagementSystem.Data;
using TaskManagementSystem.Helpers;
using TaskManagementSystem.Models;

namespace TaskManagementSystem.Controllers
{
    [AuthorizeUser]
    public class ProfileController : Controller
    {
        private readonly ApplicationDbContext db = new ApplicationDbContext();
        private readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
        private const long MaxFileSize = 2 * 1024 * 1024; // 2 MB

        // GET: /Profile
        public ActionResult Index()
        {
            int userId = SessionHelper.GetUserId(Session);
            var user = db.Users.Find(userId);
            if (user == null) return RedirectToAction("Logout", "Account");

            var vm = new EditProfileViewModel
            {
                UserId = user.UserId,
                FullName = user.FullName,
                Email = user.Email,
                CurrentProfilePicture = user.ProfilePicture
            };
            return View(vm);
        }

        // POST: /Profile/EditProfile
        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult EditProfile(EditProfileViewModel model)
        {
            // Remove file validation from ModelState (handled manually)
            ModelState.Remove("ProfilePictureFile");

            if (!ModelState.IsValid) return View("Index", model);

            int userId = SessionHelper.GetUserId(Session);
            var user = db.Users.Find(userId);
            if (user == null) return RedirectToAction("Logout", "Account");

            // Check email uniqueness (excluding current user)
            bool emailTaken = db.Users.Any(u => u.Email == model.Email && u.UserId != userId);
            if (emailTaken)
            {
                ModelState.AddModelError("Email", "This email is already used by another account.");
                model.CurrentProfilePicture = user.ProfilePicture;
                return View("Index", model);
            }

            // Handle profile picture upload
            var file = Request.Files["ProfilePictureFile"];
            if (file != null && file.ContentLength > 0)
            {
                string ext = Path.GetExtension(file.FileName).ToLower();
                if (!Array.Exists(AllowedExtensions, e => e == ext))
                {
                    ModelState.AddModelError("ProfilePictureFile", "Only JPG, PNG, GIF, WEBP files allowed.");
                    model.CurrentProfilePicture = user.ProfilePicture;
                    return View("Index", model);
                }
                if (file.ContentLength > MaxFileSize)
                {
                    ModelState.AddModelError("ProfilePictureFile", "File size must be under 2MB.");
                    model.CurrentProfilePicture = user.ProfilePicture;
                    return View("Index", model);
                }

                // Save file
                string uploadDir = Server.MapPath("~/Uploads/Profiles/");
                if (!Directory.Exists(uploadDir)) Directory.CreateDirectory(uploadDir);

                // Delete old picture (if not default)
                if (!string.IsNullOrEmpty(user.ProfilePicture))
                {
                    string oldPath = Path.Combine(uploadDir, user.ProfilePicture);
                    if (System.IO.File.Exists(oldPath)) System.IO.File.Delete(oldPath);
                }

                string fileName = $"avatar_{userId}_{DateTime.Now.Ticks}{ext}";
                file.SaveAs(Path.Combine(uploadDir, fileName));
                user.ProfilePicture = fileName;

                // Update session so sidebar updates immediately
                Session["ProfilePicture"] = fileName;
            }

            user.FullName = model.FullName;
            user.Email = model.Email;
            db.SaveChanges();

            // Update session name
            Session["UserName"] = user.FullName;

            db.ActivityLogs.Add(new ActivityLog
            {
                UserId = userId,
                Action = $"{user.FullName} updated their profile."
            });
            db.SaveChanges();

            TempData["Success"] = "Profile updated successfully!";
            return RedirectToAction("Index");
        }

        // POST: /Profile/ChangePassword
        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                // Reload profile view with password errors
                int uid = SessionHelper.GetUserId(Session);
                var u = db.Users.Find(uid);
                var pvm = new EditProfileViewModel
                {
                    UserId = u.UserId,
                    FullName = u.FullName,
                    Email = u.Email,
                    CurrentProfilePicture = u.ProfilePicture
                };
                ViewBag.PasswordError = "Please fix the errors below.";
                return View("Index", pvm);
            }

            int userId = SessionHelper.GetUserId(Session);
            var user = db.Users.Find(userId);

            if (!PasswordHelper.Verify(model.CurrentPassword, user.PasswordHash))
            {
                TempData["PasswordError"] = "Current password is incorrect.";
                return RedirectToAction("Index");
            }

            user.PasswordHash = PasswordHelper.Hash(model.NewPassword);
            db.SaveChanges();

            db.ActivityLogs.Add(new ActivityLog
            {
                UserId = userId,
                Action = $"{user.FullName} changed their password."
            });
            db.SaveChanges();

            TempData["Success"] = "Password changed successfully!";
            return RedirectToAction("Index");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}