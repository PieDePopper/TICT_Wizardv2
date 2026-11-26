using System;
using System.Collections.Generic;
using System.Text;

namespace TICT_Wizardv2.Models
{
    public class Metadata
    {
        public string File { get; set; }
        public int ChunkIndex { get; set; }
        public string ChunkText { get; set; }
    }
}
