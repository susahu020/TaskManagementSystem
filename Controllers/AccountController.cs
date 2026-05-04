using System;
using System.Configuration;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Web.Mvc;
using TaskManagementSystem.Data;
using TaskManagementSystem.Helpers;
using TaskManagementSystem.Models;

namespace TaskManagementSystem.Controllers
{
    public class AccountController : Controller
    {
        private readonly ApplicationDbContext db = new ApplicationDbContext();

        public ActionResult Login()
        {
            if (Session["UserId"] != null) return RedirectToAction("Index", "Dashboard");
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult Login(LoginViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            string hashed = PasswordHelper.Hash(model.Password);
            var user = db.Users.FirstOrDefault(u => u.Email == model.Email && u.PasswordHash == hashed);

            if (user == null)
            {
                ModelState.AddModelError("", "Invalid email or password.");
                return View(model);
            }

            Session["UserId"] = user.UserId;
            Session["UserName"] = user.FullName;
            Session["UserEmail"] = user.Email;
            Session["Role"] = user.Role;
            Session["ProfilePicture"] = user.ProfilePicture;

            // Set LastProjectId at login so Board link always opens a real board
            if (Session["LastProjectId"] == null)
            {
                var lastProject = db.Projects
                                    .OrderByDescending(p => p.CreatedAt)
                                    .Select(p => p.ProjectId)
                                    .FirstOrDefault();
                if (lastProject != 0)
                    Session["LastProjectId"] = lastProject;
            }

            db.ActivityLogs.Add(new ActivityLog
            {
                UserId = user.UserId,
                Action = $"{user.FullName} signed in."
            });
            db.SaveChanges();

            return RedirectToAction("Index", "Dashboard");
        }

        public ActionResult Register()
        {
            if (Session["UserId"] != null) return RedirectToAction("Index", "Dashboard");
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            if (db.Users.Any(u => u.Email == model.Email))
            {
                ModelState.AddModelError("Email", "Email is already registered.");
                return View(model);
            }

            var user = new User
            {
                FullName = model.FullName,
                Email = model.Email,
                PasswordHash = PasswordHelper.Hash(model.Password),
                Role = "Member"
            };
            db.Users.Add(user);
            db.SaveChanges();

            TempData["Success"] = "Account created! Please sign in.";
            return RedirectToAction("Login");
        }

        // ── Forgot Password ─────────────────────────────────────

        public ActionResult ForgotPassword()
        {
            if (Session["UserId"] != null) return RedirectToAction("Index", "Dashboard");
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult ForgotPassword(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                ViewBag.Error = "Please enter your email address.";
                return View();
            }

            var user = db.Users.FirstOrDefault(u => u.Email == email.Trim());

            // Always show success — never reveal whether the email exists
            if (user != null)
            {
                // Generate secure token, valid 1 hour
                string token = Guid.NewGuid().ToString("N");
                user.ResetToken = token;
                user.ResetTokenExpiry = DateTime.Now.AddHours(1);
                db.SaveChanges();

                string resetUrl = Url.Action("ResetPassword", "Account",
                    new { token = token }, Request.Url.Scheme);

                string emailError = SendResetEmail(user.Email, user.FullName, resetUrl);

                // In debug mode show the error so you can diagnose SMTP issues
                if (!string.IsNullOrEmpty(emailError) && IsDebug())
                {
                    ViewBag.Error = "SMTP Error (debug): " + emailError;
                    ViewBag.DebugLink = resetUrl; // show link directly so you can test
                    return View();
                }
            }

            ViewBag.Success = "If that email is registered, a reset link has been sent.";
            return View();
        }

        public ActionResult ResetPassword(string token)
        {
            if (string.IsNullOrEmpty(token)) return RedirectToAction("Login");

            var user = db.Users.FirstOrDefault(u =>
                u.ResetToken == token &&
                u.ResetTokenExpiry > DateTime.Now);

            if (user == null)
            {
                TempData["Error"] = "This reset link is invalid or has expired.";
                return RedirectToAction("Login");
            }

            ViewBag.Token = token;
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public ActionResult ResetPassword(string token, string newPassword, string confirmPassword)
        {
            if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 6)
            {
                ViewBag.Error = "Password must be at least 6 characters.";
                ViewBag.Token = token;
                return View();
            }

            if (newPassword != confirmPassword)
            {
                ViewBag.Error = "Passwords do not match.";
                ViewBag.Token = token;
                return View();
            }

            var user = db.Users.FirstOrDefault(u =>
                u.ResetToken == token &&
                u.ResetTokenExpiry > DateTime.Now);

            if (user == null)
            {
                TempData["Error"] = "This reset link is invalid or has expired.";
                return RedirectToAction("Login");
            }

            user.PasswordHash = PasswordHelper.Hash(newPassword);
            user.ResetToken = null;
            user.ResetTokenExpiry = null;
            db.SaveChanges();

            db.ActivityLogs.Add(new ActivityLog
            {
                UserId = user.UserId,
                Action = $"{user.FullName} reset their password."
            });
            db.SaveChanges();

            TempData["Success"] = "Password reset successfully! Please sign in.";
            return RedirectToAction("Login");
        }

        public ActionResult Logout()
        {
            Session.Clear();
            return RedirectToAction("Login");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }

        // ── Private helpers ──────────────────────────────────────

        /// <summary>
        /// Sends the password reset email using explicit SmtpClient with SSL.
        /// Reads credentials from Web.config appSettings.
        /// Returns null on success, or the error message on failure.
        /// </summary>
        private string SendResetEmail(string toEmail, string toName, string resetUrl)
        {
            try
            {
                // Read from Web.config <appSettings>
                string host = ConfigurationManager.AppSettings["SmtpHost"] ?? "smtp.gmail.com";
                int port = int.Parse(ConfigurationManager.AppSettings["SmtpPort"] ?? "587");
                string user = ConfigurationManager.AppSettings["SmtpUser"] ?? "";
                string pass = ConfigurationManager.AppSettings["SmtpPass"] ?? "";
                string from = ConfigurationManager.AppSettings["SmtpFrom"] ?? user;
                string fromName = ConfigurationManager.AppSettings["SmtpFromName"] ?? "TaskManager";

                if (string.IsNullOrWhiteSpace(user) || user.Contains("YOUR_"))
                    return "SMTP credentials not configured in Web.config appSettings.";

                var mail = new MailMessage
                {
                    From = new MailAddress(from, fromName),
                    Subject = "Reset your TaskManager password",
                    IsBodyHtml = true,
                    Body = $@"
<!DOCTYPE html>
<html>
<body style='font-family:sans-serif;background:#f0f2f7;padding:32px'>
  <div style='max-width:480px;margin:0 auto;background:#fff;border-radius:14px;
              padding:36px;box-shadow:0 4px 20px rgba(0,0,0,.08)'>
    <div style='width:42px;height:42px;background:linear-gradient(135deg,#185FA5,#378ADD);
                border-radius:10px;display:flex;align-items:center;justify-content:center;
                margin:0 auto 20px'>
      <span style='color:#fff;font-size:20px'>&#9783;</span>
    </div>
    <h2 style='color:#1a1d2e;text-align:center;font-size:1.3rem;margin:0 0 8px'>
      Reset your password
    </h2>
    <p style='color:#7b82a0;text-align:center;font-size:.85rem;margin:0 0 24px'>
      Hi {System.Web.HttpUtility.HtmlEncode(toName)},
    </p>
    <p style='color:#4b5563;font-size:.9rem;line-height:1.6;margin:0 0 24px'>
      Someone requested a password reset for your TaskManager account.
      Click the button below to set a new password. This link expires in <strong>1 hour</strong>.
    </p>
    <div style='text-align:center;margin:0 0 24px'>
      <a href='{resetUrl}'
         style='display:inline-block;padding:12px 32px;background:#185FA5;
                color:#fff;border-radius:9px;text-decoration:none;
                font-weight:700;font-size:.95rem;
                box-shadow:0 4px 14px rgba(24,95,165,.35)'>
        Reset Password
      </a>
    </div>
    <p style='color:#a0a8c0;font-size:.75rem;text-align:center;margin:0'>
      If you didn't request this, you can safely ignore this email.<br/>
      This link will expire in 1 hour.
    </p>
    <hr style='border:none;border-top:1px solid #e4e7ef;margin:20px 0 16px'/>
    <p style='color:#c0c8d8;font-size:.7rem;text-align:center;margin:0'>
      TaskManager · Sent to {System.Web.HttpUtility.HtmlEncode(toEmail)}
    </p>
  </div>
</body>
</html>"
                };

                mail.To.Add(new MailAddress(toEmail));

                // Explicit SmtpClient — this is the correct way for Gmail + SSL
                // The <system.net><mailSettings> approach does NOT support enableSsl
                using (var smtp = new SmtpClient(host, port))
                {
                    smtp.EnableSsl = true;   // REQUIRED for Gmail port 587
                    smtp.UseDefaultCredentials = false;  // MUST be false before setting credentials
                    smtp.Credentials = new NetworkCredential(user, pass);
                    smtp.DeliveryMethod = SmtpDeliveryMethod.Network;
                    smtp.Timeout = 15000;  // 15 seconds

                    smtp.Send(mail);
                }

                return null; // success
            }
            catch (Exception ex)
            {
                return ex.Message + (ex.InnerException != null ? " | " + ex.InnerException.Message : "");
            }
        }

        private bool IsDebug()
        {
#if DEBUG
            return true;
#else
            return false;
#endif
        }
    }
}