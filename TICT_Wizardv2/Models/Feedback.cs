using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TICT_Wizardv2.Models
{
    public class Feedback
    {
        public Guid Id { get; set; }
        public Guid ConversationId { get; set; }
        public string Value { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // relations
        public Conversation? Conversation { get; set; }
    }
}
