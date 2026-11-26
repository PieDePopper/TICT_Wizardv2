using System;
using System.Collections.Generic;
using System.Text;
using TICT_Wizardv2.Models;

namespace TICT_Wizardv2.Services.AIService
{
    internal interface IAIService
    {
        Task<Answer> GenerateAnswerAsync(
            Question question,
            CancellationToken cancellationToken = default);
    }
}
