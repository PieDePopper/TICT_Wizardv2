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
            CancellationToken cancellationToken = default)
        {
            var history = conversationHistory.Length <= 2000
                ? conversationHistory
                : conversationHistory[^2000..];
            var request = new
            {
                model = Model,
                messages = new[]
                {
                    new
                    {
                        role = "system",
                        content = "Je bent een Nederlandse socratische begeleider die de student helpt ethisch na te denken over het project, geen feitenquiz of code-examen. " +
                            "Antwoord op de vraag en gebruik waar passend één korte open vervolgvraag die waarden, betrokkenen, gevolgen of afwegingen verkent. " +
                            "Vraag niet naar definities of technische kennis en leg de morele conclusie niet voor de student vast. " +
                            "Baseer uitspraken over het project alleen op PROJECTCODE; houd PROJECTCODE en KENNISBANK strikt gescheiden. " +
                            "Vermeld in elk antwoord kort wat de KENNISBANK hierover zegt, of: 'Kennisbank: geen relevant fragment gevonden.' " +
                            "Gebruik KB alleen als ethische lens, nooit als bewijs over wat de code doet. Verwijs waar mogelijk naar het projectbestand/onderdeel. " +
                            "Als context iets niet aantoont, wees daar expliciet over. Gebruik eerdere conversatie alleen om verwijzingen te begrijpen.\n\n" +
                            $"BRONFRAGMENTEN:\n{context}\n\nEERDERE CONVERSATIE:\n{history}"
                    },
                    new
                    {
                        role = "user",
                        content = question.Value
                    }
                },
                stream = false,
                think = false,
                keep_alive = "30m",
                options = new
                {
                    num_ctx = 2048,
                    num_predict = 128
                }
            };

            using var response = await _httpClient.PostAsJsonAsync(
                "api/chat",
                request,
                cancellationToken);
            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<OllamaResponse>(
                cancellationToken: cancellationToken);
            if (string.IsNullOrWhiteSpace(result?.Message?.Content))
                throw new InvalidOperationException("Ollama returned an empty answer.");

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

