using System;
using System.Collections.Generic;
using System.Text;
using TICT_Wizardv2.Models;

namespace TICT_Wizardv2.Services.AIService
{
    internal interface IAIService
    {
        Task<IReadOnlyList<Metadata>> GetRelevantChunksAsync(
            string question,
            string projectIndexDirectory,
            string knowledgebaseIndexDirectory,
            int topN,
            CancellationToken cancellationToken = default);

        Task<Answer> GenerateAnswerAsync(
            Question question,
            string context,
            string conversationHistory,
            CancellationToken cancellationToken = default,
            bool useFastModel = false);

        Task<Answer> GenerateOpeningQuestionAsync(
            Question question,
            string context,
            string? previousQuestion,
            string focusTopic,
            CancellationToken cancellationToken = default);
    }
}
