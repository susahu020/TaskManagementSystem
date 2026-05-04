using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Web;

namespace TaskManagementSystem.Models
{
    [Table("ActivityLogs")]
    public class ActivityLog
    {
        [Key]
        public int LogId { get; set; }

        public int? UserId { get; set; }

        [Required, StringLength(200)]
        public string Action { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        [ForeignKey("UserId")]
        public virtual User User { get; set; }
    }
}