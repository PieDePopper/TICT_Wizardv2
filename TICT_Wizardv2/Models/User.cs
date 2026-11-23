using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TICT_Wizardv2.Models
{
    public class User
    {   
        public Guid Id { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public string Passwordhash { get; set; }
        public string Salt { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // relations
        public ICollection<Conversation> Conversations { get; set; } = new List<Conversation>();

    }
}
