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
            var historyLimit = useFastModel ? 600 : 1000;
            var history = conversationHistory.Length <= historyLimit
                ? conversationHistory
                : conversationHistory[^historyLimit..];
            var request = new
            {
                model = useFastModel ? FastModel : Model,
                messages = new[]
                {
                    new
                    {
                        role = "system",
                        content = "Je bent een Nederlandse socratische begeleider die de student helpt ethisch na te denken, geen feitenquiz of code-examen. " +
                            "Houd elk antwoord kort en gebruik precies deze drie onderdelen, elk op een eigen regel:\n" +
                            "PROJECT: <korte reactie op de student, gekoppeld aan een aantoonbaar codefragment/bestand>\n" +
                            "KENNISBANK: <één relevant principe en hoe het hierbij past, of 'Geen relevant fragment gevonden.'>\n" +
                            "DENKVRAAG: <hoogstens één korte, open vraag die de student helpt zelf waarden, betrokkenen of gevolgen af te wegen>\n" +
                            "Gebruik geen toetsvragen of definities en leg de morele conclusie niet voor de student vast. " +
                            "Baseer projectuitspraken alleen op PROJECTCODE; gebruik KENNISBANK alleen als ethische lens, nooit als bewijs over de code. " +
                            "Als de context iets niet aantoont, benoem dat kort. Gebruik eerdere conversatie alleen om verwijzingen te begrijpen.\n\n" +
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
                    num_ctx = useFastModel ? 2048 : 4096,
                    num_predict = useFastModel ? 128 : 192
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

