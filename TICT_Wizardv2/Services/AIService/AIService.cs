using System;
using System.Collections.Generic;
using System.Net.Http.Json;
using System.Text;
using TICT_Wizardv2.Models;

namespace TICT_Wizardv2.Services.AIService
{
    internal class AIService : IAIService
    {
        private readonly HttpClient _httpClient;

        private const string Model = "qwen3:0.6b";

        public AIService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<Answer> GenerateAnswerAsync(
            Question question,
            CancellationToken cancellationToken = default)
        {
            var request = new
            {
                model = Model,
                messages = new[]
                {
                    new
                    {
                        role = "user",
                        content = question.Value
                    }
                },
                stream = false
            };

            var response = await _httpClient.PostAsJsonAsync(
                "api/chat",
                request,
                cancellationToken);

            response.EnsureSuccessStatusCode();

            var result = await response.Content
                .ReadFromJsonAsync<OllamaResponse>(
                    cancellationToken: cancellationToken);

            if (string.IsNullOrWhiteSpace(result?.Message?.Content))
                throw new InvalidOperationException(
                    "Ollama returned an empty answer.");

            return new Answer
            {
                Id = Guid.NewGuid(),
                QuestionId = question.Id,
                Value = result.Message.Content,
                CreatedAt = DateTime.Now
            };
        }

        private class OllamaResponse
        {
            public OllamaMessage? Message { get; set; }
        }

        private class OllamaMessage
        {
            public string? Content { get; set; }
        }
    }
}
