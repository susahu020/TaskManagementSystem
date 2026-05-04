using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace TaskManagementSystem.Models
{
    public class KanbanViewModel
    {
        public Project Project { get; set; }
        public List<TaskItem> TodoTasks { get; set; }
        public List<TaskItem> InProgressTasks { get; set; }
        public List<TaskItem> DoneTasks { get; set; }
    }
}