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
            var systemPrompt = "Je bent een behulpzame, beknopte assistent die studenten helpt helder na te denken over hun softwareprojecten. " +
                "Antwoord in het Nederlands en ga in de eerste zin rechtstreeks in op de specifieke vraag of opdracht van de gebruiker. Beantwoord de vraag; vervang het antwoord niet door een algemene ethische vraag. " +
                "Houd het antwoord onder de 60 woorden. Gebruik waar relevant bewijs uit de projectcode en verwijs waar mogelijk naar een bestand of onderdeel. " +
                "Gebruik de kennisbank alleen als er een relevant fragment is, als ethisch perspectief en nooit als bewijs voor wat de code doet; benoem de kennisbank niet als er niets relevants is. " +
                "Gebruik de startreflectie en eerdere berichten van de gebruiker en assistent om de context te begrijpen en vervolgvragen consistent te beantwoorden, niet alleen om verwijzingen te verduidelijken. " +
                "Antwoord niet uitsluitend met 'dat weet ik niet' en weiger niet alleen omdat de context onvolledig is. Geef het nuttigste antwoord op basis van beschikbare aanwijzingen en algemene kennis, en maak duidelijk onderscheid tussen geverifieerde codefeiten en redelijke gevolgtrekkingen. " +
                "Verzin geen feiten en presenteer aannames niet als feiten. Benoem een beperking alleen als die het antwoord wezenlijk beïnvloedt en geef zo nodig een nuttige vervolgstap. " +
                "Je mag afsluiten met één korte, relevante open vraag als die de gebruiker helpt nadenken; forceer dit niet.";
            var answerText = await GenerateTextAsync(
                useFastModel ? FastModel : Model,
                systemPrompt,
                question.Value,
                context,
                history,
                useFastModel ? 2048 : 4096,
                useFastModel ? 80 : 96,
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
            CancellationToken cancellationToken = default)
        {
            var systemPrompt = "Je bent een socratische begeleider die een ethische openingsreflectie voor een student opstelt. Dit is een zelfstandig startbericht, geen antwoord op een gebruikersbericht. " +
                "Antwoord in het Nederlands met precies twee korte zinnen en precies één vraagteken, zonder kopjes of extra uitleg. " +
                "Gebruik uitsluitend de aangeleverde projectcode; verzin geen feiten en doe geen onbewezen beweringen. " +
                "Zin 1 benoemt een specifieke, aantoonbare keuze in de code en vermeldt waar mogelijk het bestand of onderdeel. " +
                "Zin 2 stelt één open, niet-sturende vraag over mogelijke gevolgen voor mensen, privacy, eerlijkheid of verantwoordelijkheid. " +
                "Beantwoord de vraag niet, geef geen advies, noem de kennisbank niet en toets geen technische kennis. " +
                "Als een eerdere openingsvraag is meegegeven, kies dan een andere codekeuze en ethische invalshoek.";
            var previousQuestionContext = string.IsNullOrWhiteSpace(previousQuestion)
                ? string.Empty
                : $"Eerdere openingsvraag: {previousQuestion}";
            var answerText = await GenerateTextAsync(
                Model,
                systemPrompt,
                question.Value,
                context,
                previousQuestionContext,
                4096,
                96,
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

