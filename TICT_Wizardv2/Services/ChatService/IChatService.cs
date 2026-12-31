using System;
using System.Collections.Generic;
using System.Text;
using TICT_Wizardv2.Models;

namespace TICT_Wizardv2.Services.ChatService
{
    internal interface IChatService
    {
        Task<Answer> SendQuestionAsync(
            Question question,
            string context,
            string conversationHistory,
            CancellationToken cancellationToken = default,
            bool useFastModel = false);

        Task<Answer> GenerateOpeningQuestionAsync(
            string context,
            string? previousQuestion,
            string focusTopic,
            CancellationToken cancellationToken = default);
    }
}
