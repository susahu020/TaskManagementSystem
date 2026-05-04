using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TaskManagementSystem.Models
{
    [Table("Users")]
    public class User
    {
        [Key]
        public int UserId { get; set; }

        [Required, StringLength(100)]
        [Display(Name = "Full Name")]
        public string FullName { get; set; }

        [Required, EmailAddress, StringLength(100)]
        public string Email { get; set; }

        [Required]
        public string PasswordHash { get; set; }

        public string Role { get; set; } = "Member";

        public string ProfilePicture { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // FIX #5: Password reset fields
        // Add via EF migration: Add-Migration AddResetToken, then Update-Database
        public string ResetToken { get; set; }
        public DateTime? ResetTokenExpiry { get; set; }

        public virtual ICollection<TaskItem> AssignedTasks { get; set; }
        public virtual ICollection<Project> CreatedProjects { get; set; }
        public virtual ICollection<Comment> Comments { get; set; }
    }
}