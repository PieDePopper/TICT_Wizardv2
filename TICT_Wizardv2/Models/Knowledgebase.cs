using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TICT_Wizardv2.Models
{
    public class Knowledgebase
    {
        public Guid Id { get; set; }
        public string FilePath { get; set; }
        public string Title { get; set; }
        public DateTime UploadedAt { get; set; } = DateTime.Now;

        // relations
        public ICollection<Conversation> Conversations { get; set; } = new List<Conversation>();
    }
}
