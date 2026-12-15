using System;
using System.Collections.Generic;
using System.Text;

namespace TICT_Wizardv2.Services.ProjectService
{
    public interface IProjectService
    {
        Task<string> ReadSolutionAsync(CancellationToken cancellationToken = default);
        Task<string> ReadKnowledgebaseAsync(CancellationToken cancellationToken = default);
        Task<string> GetRelevantContextAsync(
            string question,
            CancellationToken cancellationToken = default,
            bool includeKnowledgebase = true,
            int topN = 3,
            bool requireOpenSolution = false);
        Task<bool> HasOpenSolutionAsync(CancellationToken cancellationToken = default);
    }
}
