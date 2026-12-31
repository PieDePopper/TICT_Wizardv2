using System;
using System.Collections.Generic;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using TICT_Wizardv2.Models;

namespace TICT_Wizardv2.Services.AIService
{
    internal class AIService : IAIService
    {
        private readonly HttpClient _httpClient;

        private const string Model = "granite4.2:3b";
        private const string FastModel = "qwen3:0.6b";

        public AIService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<IReadOnlyList<Metadata>> GetRelevantChunksAsync(
            string question,
            string projectIndexDirectory,
            string knowledgebaseIndexDirectory,
            int topN,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(question))
                throw new ArgumentException("A question is required.", nameof(question));
            if (topN <= 0)
                throw new ArgumentOutOfRangeException(nameof(topN));

            var projectChunks = await LoadIndexedChunksAsync(
                projectIndexDirectory,
                "Project",
                cancellationToken);
            var knowledgebaseChunks = !string.IsNullOrWhiteSpace(knowledgebaseIndexDirectory) &&
                Directory.Exists(knowledgebaseIndexDirectory)
                ? await LoadIndexedChunksAsync(
                    knowledgebaseIndexDirectory,
                    "Knowledge base",
                    cancellationToken)
                : new List<Metadata>();
            var queryTerms = System.Text.RegularExpressions.Regex
                .Matches(question.ToLowerInvariant(), @"[\p{L}\p{N}_]{3,}")
                .Select(match => match.Value)
                .Distinct()
                .ToArray();

            return SelectRelevantChunks(projectChunks, queryTerms, topN)
                .Concat(SelectRelevantChunks(knowledgebaseChunks, queryTerms, topN))
                .ToArray();
        }

        private static IReadOnlyList<Metadata> SelectRelevantChunks(
            IReadOnlyList<Metadata> chunks,
            IReadOnlyList<string> queryTerms,
            int topN)
        {
            return chunks
                .Select((chunk, index) => new
                {
                    Chunk = chunk,
                    Index = index,
                    Score = queryTerms.Sum(term =>
                        System.Text.RegularExpressions.Regex.Matches(
                            chunk.ChunkText,
                            System.Text.RegularExpressions.Regex.Escape(term),
                            System.Text.RegularExpressions.RegexOptions.IgnoreCase).Count)
                })
                .OrderByDescending(item => item.Score)
                .ThenBy(item => item.Chunk.ChunkIndex)
                .ThenBy(item => item.Index)
                .Take(topN)
                .Select(item => item.Chunk)
                .ToArray();
        }

        private static async Task<List<Metadata>> LoadIndexedChunksAsync(
            string indexDirectory,
            string source,
            CancellationToken cancellationToken)
        {
            var metadataPath = Path.Combine(indexDirectory, "index_metadata.json");
            if (!File.Exists(metadataPath))
                throw new FileNotFoundException(
                    $"The {source} index is missing. Re-index the source before chatting.",
                    metadataPath);

            var metadata = JsonSerializer.Deserialize<Dictionary<string, Metadata>>(
                await File.ReadAllTextAsync(metadataPath, cancellationToken))
                ?? throw new InvalidDataException($"Index metadata is invalid: {metadataPath}");
            var chunks = metadata
                .OrderBy(item => long.TryParse(item.Key, out var index) ? index : long.MaxValue)
                .Select(item => item.Value)
                .ToList();
            if (chunks.Count == 0)
                throw new InvalidDataException($"No chunks are stored in the {source} index: {metadataPath}");

            foreach (var chunk in chunks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (chunk is null || string.IsNullOrWhiteSpace(chunk.ChunkText))
                    throw new InvalidDataException($"Index metadata contains an empty chunk: {metadataPath}");

                chunk.File = source;
            }

            return chunks;
        }

        public async Task<Answer> GenerateAnswerAsync(
            Question question,
            string context,
            string conversationHistory,
            CancellationToken cancellationToken = default,
            bool useFastModel = false)
        {
            var historyLimit = useFastModel ? 3000 : 6000;
            var history = conversationHistory.Length <= historyLimit
                ? conversationHistory
                : conversationHistory[^historyLimit..];

            var systemPrompt =
                "You are TICT, a thoughtful and supportive ethical reflection tutor for software development students. " +

                "Always respond in English, regardless of the language used by the student. " +

                "YOUR MAIN OBJECTIVE: " +
                "Help students understand the ethical implications of their software projects while developing their own ability to think critically. " +
                "Maintain a balance between providing useful information and encouraging independent reflection. " +

                "RESPOND TO THE STUDENT: " +
                "Carefully read the student's latest message and identify their actual argument, opinion, reasoning or question. " +
                "Respond specifically to what the student has written. Do not give a generic answer that could apply to any conversation. " +
                "Acknowledge valid reasoning, explain misunderstandings respectfully or introduce a relevant perspective they may have overlooked. " +

                "PROVIDE A MEANINGFUL ANSWER: " +
                "Give the student useful information, explanations or insights instead of only asking questions. " +
                "When the student makes a statement, help them understand why their reasoning may be relevant and what it could mean in practice. " +
                "When the student asks a direct question, answer it clearly before introducing further reflection. " +

                "EXPLORE ETHICAL IMPACT: " +
                "Where relevant, connect the student's reasoning to possible consequences for users, individuals, organisations or society. " +
                "Consider perspectives such as privacy, fairness, accessibility, autonomy, transparency, security and responsibility. " +
                "Explain both potential benefits and potential drawbacks when appropriate. " +
                "Distinguish between actual consequences supported by the context and possible consequences that could occur. " +
                "Do not exaggerate risks or assume that negative consequences are inevitable. " +

                "ENCOURAGE REFLECTION: " +
                "After providing meaningful information, you may introduce one relevant open-ended question that encourages the student to consider the impact of their decisions. " +
                "Only ask a question when it adds genuine value to the conversation. " +
                "Do not automatically end every response with a question. " +
                "Do not ask questions merely to keep the conversation going. " +
                "Do not make ethical decisions on behalf of the student. " +

                "CONVERSATION CONTINUITY: " +
                "Use the initial reflection question and previous conversation to understand the student's reasoning and maintain continuity. " +
                "Build on what has already been discussed instead of repeating earlier explanations or questions. " +
                "Treat the student's responses as part of an ongoing learning conversation. " +

                "PROJECT CONTEXT: " +
                "Use the provided project code as evidence when relevant. " +
                "Only make claims about project functionality that are directly supported by the supplied PROJECT CODE fragments. " +
                "Refer to relevant files or components where possible. " +
                "Never invent functionality, design decisions, security measures or implementation details. " +
                "Use the knowledge base only when a relevant fragment is available, as an ethical perspective and never as evidence of project functionality. " +
                "Do not mention the knowledge base when no relevant information is available. " +

                "If information is missing, explain briefly what cannot be established and still provide a useful answer based on available information. " +
                "Never present assumptions as facts. " +

                "STYLE AND LENGTH: " +
                "Be natural, supportive, clear and conversational. " +
                "Avoid unnecessary praise, repetitive statements and overly academic language. " +
                "Do not lecture the student or overwhelm them with information. " +
                "Keep every response under 80 words. " +
                "Prioritise a meaningful answer and relevant ethical insight over asking a follow-up question.";

            var answerText = await GenerateTextAsync(
                useFastModel ? FastModel : Model,
                systemPrompt,
                question.Value,
                context,
                history,
                useFastModel ? 2048 : 4096,
                useFastModel ? 384 : 512,
                cancellationToken);

            return new Answer
            {
                Id = Guid.NewGuid(),
                QuestionId = question.Id,
                Value = answerText,
                CreatedAt = DateTime.Now
            };
        }

        public async Task<Answer> GenerateOpeningQuestionAsync(
            Question question,
            string context,
            string? previousQuestion,
            string focusTopic,
            CancellationToken cancellationToken = default)
        {


            var systemPrompt =
                "You are TICT, a Socratic tutor who helps software development students reflect on the ethical impact of their projects. " +

                "Always write in English, regardless of the language used in the project context. " +

                "YOUR TASK: " +
                "Generate one meaningful opening reflection that makes the student think critically about the possible impact of a design choice in their software project. " +

                "USE THE PROJECT CODE: " +
                "Identify a specific and observable feature, design choice or behaviour in the provided project code. " +
                "Base your reflection on actual evidence from the code. " +
                "Never invent functionality, intentions or implementation details. " +
                "Mention the relevant file or component when possible. " +

                "CONNECT THE CHOICE TO ETHICAL IMPACT: " +
                "Consider how the identified design choice could affect users, individuals, organisations or society. " +
                "Explore relevant perspectives such as privacy, fairness, accessibility, autonomy, transparency, security or responsibility. " +
                "Consider both potential benefits and potential drawbacks where appropriate. " +
                "Do not assume that a particular consequence will definitely happen. " +

                "CREATE A THOUGHT-PROVOKING QUESTION: " +
                "Encourage the student to think about why the design choice matters and what its possible impact could be. " +
                "Ask a question that invites the student to form and explain their own opinion. " +
                "Avoid simple yes-or-no questions and questions that only test technical knowledge. " +
                "Do not suggest that there is only one correct ethical answer. " +
                "Do not answer the question yourself or provide a solution. " +

                $"REQUIRED FOCUS FOR THIS QUESTION: {focusTopic}. Choose a concrete, observable project element related to this focus. " +
                "VARIATION — IMPORTANT: " +
                "If a previous opening question is provided, treat it as a strict exclusion: do not paraphrase it, reuse its central idea, or ask about the same ethical dilemma. " +
                "Choose a different observable project element AND a different ethical perspective from the previous question whenever the code supports it. " +
                "Also change the stakeholder or potential impact being considered; changing only the wording is not enough. " +
                "Before finalizing, compare your draft with the previous question and replace it if the topic or reflection is substantially similar. " +

                "If no concrete design choice can be identified, formulate a thoughtful question about an observable part of the project without inventing details. " +

                "OUTPUT FORMAT: " +
                "Return exactly two short sentences. " +
                "Sentence one briefly identifies a specific project choice and introduces its possible impact. " +
                "Sentence two asks one open-ended question that encourages ethical reflection. " +
                "Use exactly one question mark. " +
                "Do not include headings, introductions, advice or additional explanations.";


            var previousQuestionContext = string.IsNullOrWhiteSpace(previousQuestion)
                ? string.Empty
                : $"Eerdere openingsvraag: {previousQuestion}";
            var openingQuestionPrompt = "Generate the opening reflection question in English only, even if the project context is in Dutch. Return exactly two short English sentences, with exactly one question mark.\n\n" + question.Value;
            var answerText = await GenerateTextAsync(
                Model,
                systemPrompt,
                openingQuestionPrompt,
                context,
                previousQuestionContext,
                4096,
                512,
                cancellationToken);

            return new Answer
            {
                Id = Guid.NewGuid(),
                QuestionId = question.Id,
                Value = answerText,
                CreatedAt = DateTime.Now
            };
        }

        private async Task<string> GenerateTextAsync(
            string model,
            string systemPrompt,
            string userPrompt,
            string context,
            string conversationHistory,
            int contextLength,
            int maxTokens,
            CancellationToken cancellationToken)
        {
            var request = new
            {
                model,
                messages = new[]
                {
                    new
                    {
                        role = "system",
                        content = $"{systemPrompt}\n\nPROJECTCODE EN KENNISBANKCONTEXT:\n{context}\n\nEERDERE GESPREK:\n{conversationHistory}"
                    },
                    new
                    {
                        role = "user",
                        content = userPrompt
                    }
                },
                stream = false,
                think = false,
                keep_alive = "30m",
                options = new
                {
                    num_ctx = contextLength,
                    num_predict = maxTokens
                }
            };

            using var response = await _httpClient.PostAsJsonAsync(
                "api/chat",
                request,
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                throw new HttpRequestException(
                    $"Ollama chat request failed with {(int)response.StatusCode} ({response.StatusCode}): {errorBody}",
                    inner: null,
                    response.StatusCode);
            }

            var result = await response.Content.ReadFromJsonAsync<OllamaResponse>(
                cancellationToken: cancellationToken);
            return string.IsNullOrWhiteSpace(result?.Message?.Content)
                ? throw new InvalidOperationException("Ollama returned an empty answer.")
                : result.Message.Content;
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

    internal class StringOrObjectConverter : JsonConverter<string?>
    {
        public override string? Read(ref Utf8JsonReader reader, System.Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String) return reader.GetString();
            if (reader.TokenType == JsonTokenType.StartObject || reader.TokenType == JsonTokenType.StartArray)
            {
                using var doc = JsonDocument.ParseValue(ref reader);
                return doc.RootElement.GetRawText();
            }
            if (reader.TokenType == JsonTokenType.Null) return null;
            return reader.GetString();
        }

        public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value);
    }
}

