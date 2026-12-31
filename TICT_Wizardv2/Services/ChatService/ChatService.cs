using System;
using System.Collections.Generic;
using System.Text;
using TICT_Wizardv2.Models;
using TICT_Wizardv2.Services.AIService;

namespace TICT_Wizardv2.Services.ChatService
{
    internal class ChatService : IChatService
    {
        private readonly IAIService _aiService;

        public ChatService(IAIService aiService)
        {
            _aiService = aiService;
        }

        public async Task<Answer> SendQuestionAsync(
            Question question,
            string context,
            string conversationHistory,
            CancellationToken cancellationToken = default,
            bool useFastModel = false)
        {
            if (string.IsNullOrWhiteSpace(question.Value))
                throw new ArgumentException("Question cannot be empty.");

            if (question.Id == Guid.Empty)
                question.Id = Guid.NewGuid();

            var answer = await _aiService.GenerateAnswerAsync(
                question,
                context,
                conversationHistory,
                cancellationToken,
                useFastModel);

            question.Answer = answer;
            answer.Question = question;

            return answer;
        }

        public async Task<Answer> GenerateOpeningQuestionAsync(
            string context,
            string? previousQuestion,
            string focusTopic,
            CancellationToken cancellationToken = default)
        {
            var question = new Question
            {
                Id = Guid.NewGuid(),
                Value = "Genereer de ethische openingsvraag."
            };
            var answer = await _aiService.GenerateOpeningQuestionAsync(
                question,
                context,
                previousQuestion,
                focusTopic,
                cancellationToken);

            question.Answer = answer;
            answer.Question = question;
            return answer;
        }
    }
}
