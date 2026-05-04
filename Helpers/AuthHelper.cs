using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web;
using System.Web.Mvc;

namespace TaskManagementSystem.Helpers
{
    // ─── Session Auth Filter ──────────────────────────────────
    public class AuthorizeUserAttribute : ActionFilterAttribute
    {
        public string Role { get; set; }   // Optional: restrict to role

        public override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            var session = filterContext.HttpContext.Session;

            if (session["UserId"] == null)
            {
                filterContext.Result = new RedirectResult("/Account/Login");
                return;
            }

            if (!string.IsNullOrEmpty(Role))
            {
                string userRole = session["Role"]?.ToString();
                if (!userRole.Equals(Role, StringComparison.OrdinalIgnoreCase))
                {
                    filterContext.Result = new HttpStatusCodeResult(403, "Forbidden");
                    return;
                }
            }

            base.OnActionExecuting(filterContext);
        }
    }

    // ─── Password Helper (SHA-256) ────────────────────────────
    public static class PasswordHelper
    {
        public static string Hash(string password)
        {
            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(password));
                var sb = new StringBuilder();
                foreach (byte b in bytes) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public static bool Verify(string password, string hash)
            => Hash(password) == hash;
    }

    // ─── Session Helper ───────────────────────────────────────
    public static class SessionHelper
    {
        public static int GetUserId(HttpSessionStateBase session)
            => (int)session["UserId"];

        public static string GetUserName(HttpSessionStateBase session)
            => session["UserName"]?.ToString();

        public static string GetRole(HttpSessionStateBase session)
            => session["Role"]?.ToString();

        public static bool IsAdmin(HttpSessionStateBase session)
            => GetRole(session) == "Admin";
    }

}