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

        private static float CosineSimilarity(float[] a, float[] b)
        {
            float dot = 0, magA = 0, magB = 0;
            for (int i = 0; i < a.Length; i++) { dot += a[i] * b[i]; magA += a[i] * a[i]; magB += b[i] * b[i]; }
            magA = (float)Math.Sqrt(magA); magB = (float)Math.Sqrt(magB);
            return magA == 0 || magB == 0 ? 0 : dot / (magA * magB);
        }

        /// <summary>
        /// Loads binary embedding vectors from a file.
        /// </summary>
        /// <param name="filePath">The path to the binary embeddings file.</param>
        /// <param name="dimension">The dimension of each embedding vector.</param>
        /// <returns>A list of embedding vectors.</returns>
        private static List<float[]> LoadEmbeddings(string filePath, int dimension)
        {
            var embeddings = new List<float[]>();
            using var fs = new FileStream(filePath, System.IO.FileMode.Open, System.IO.FileAccess.Read);
            using var br = new BinaryReader(fs);
            int count = (int)(fs.Length / sizeof(float) / dimension);
            for (int i = 0; i < count; i++)
            {
                var vec = new float[dimension];
                for (int j = 0; j < dimension; j++) vec[j] = br.ReadSingle();
                embeddings.Add(vec);
            }
            return embeddings;
        }

        /// <summary>
        /// Returns the top N most relevant knowledge base chunks for a given query vector.
        /// </summary>
        /// <param name="query">The query embedding vector.</param>
        /// <param name="embeddings">The list of knowledge base embedding vectors.</param>
        /// <param name="metadata">The metadata dictionary mapping index to chunk text.</param>
        /// <param name="topN">The number of top results to return.</param>
        /// <returns>A list of the most relevant chunk texts.</returns>
        private static List<string> GetRelevantChunks(float[] query, List<float[]> embeddings, Dictionary<string, Metadata> metadata, int topN) =>
            embeddings
                .Select((vec, i) => (i, score: CosineSimilarity(query, vec)))
                .OrderByDescending(x => x.score)
                .Take(topN)
                .Where(x => metadata.ContainsKey(x.i.ToString()))
                .Select(x => metadata[x.i.ToString()].ChunkText)
                .ToList();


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

