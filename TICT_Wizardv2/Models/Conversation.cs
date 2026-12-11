using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TICT_Wizardv2.Models
{
    public class Conversation
    {
        public Guid Id { get; set; }
        public Guid ProjectId { get; set; }
        public Guid KnowledgebaseId { get; set; }
        public Guid UserId { get; set; }
        public string Title { get; set; }

        // relations
        public User? User { get; set; }
        public ICollection<Question> Questions { get; set; } = new List<Question>();
        public ICollection<Feedback>? Feedbacks { get; set; }
        public Knowledgebase? Knowledgebase { get; set; }
        public Project? Project { get; set; }

    }
}
