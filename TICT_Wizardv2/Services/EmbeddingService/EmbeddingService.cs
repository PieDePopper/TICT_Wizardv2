using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using FaissMask;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using TICT_Wizardv2.Models;
using UglyToad.PdfPig;

namespace TICT_Wizardv2.Services.EmbeddingService
{
    public class EmbeddingService : IEmbeddingService
    {
        private const uint LoadLibrarySearchDefaultDirs = 0x00001000;
        private static readonly object NativeLibraryLock = new();
        private static IntPtr _nativeDirectoryCookie;
        private readonly ILogger<EmbeddingService> _logger;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetDefaultDllDirectories(uint directoryFlags);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr AddDllDirectory(string newDirectory);

        /// <summary>
        /// Initializes the embedding service with a logger.
        /// </summary>
        /// <param name="logger">The logger instance.</param>
        public EmbeddingService(ILogger<EmbeddingService> logger)
        {
            _logger = logger;
            ConfigureNativeLibrarySearchPath();
        }

        private static void ConfigureNativeLibrarySearchPath()
        {
            lock (NativeLibraryLock)
            {
                if (_nativeDirectoryCookie != IntPtr.Zero)
                    return;

                var runtimeIdentifier = RuntimeInformation.ProcessArchitecture switch
                {
                    Architecture.X64 => "win-x64",
                    Architecture.Arm64 => "win-arm64",
                    _ => throw new PlatformNotSupportedException(
                        $"FAISS is not packaged for {RuntimeInformation.ProcessArchitecture}.")
                };
                var assemblyDirectory = Path.GetDirectoryName(typeof(EmbeddingService).Assembly.Location)
                    ?? throw new InvalidOperationException("Unable to locate the embedding service assembly.");
                var nativeDirectory = Path.Combine(assemblyDirectory, "runtimes", runtimeIdentifier, "native");

                if (!File.Exists(Path.Combine(nativeDirectory, "faiss.dll")))
                    nativeDirectory = assemblyDirectory;

                if (!File.Exists(Path.Combine(nativeDirectory, "faiss.dll")))
                    throw new DirectoryNotFoundException(
                        $"FAISS native libraries were not found in '{nativeDirectory}' or the runtime-specific folder.");

                if (!SetDefaultDllDirectories(LoadLibrarySearchDefaultDirs))
                    throw new Win32Exception(Marshal.GetLastWin32Error());

                _nativeDirectoryCookie = AddDllDirectory(nativeDirectory);
                if (_nativeDirectoryCookie == IntPtr.Zero)
                    throw new Win32Exception(Marshal.GetLastWin32Error());
            }
        }

        #region File Handling

        /// <summary>
        /// Extracts a ZIP file to a directory with the same name.
        /// </summary>
        /// <param name="zip_path">The path to the ZIP file.</param>
        /// <returns>The path to the extracted directory.</returns>
        public string extract_zip(string zip_path)
        {
            if (string.IsNullOrWhiteSpace(zip_path))
                throw new ArgumentException("zipPath must be provided", nameof(zip_path));

            if (!File.Exists(zip_path))
                throw new FileNotFoundException("ZIP file not found", zip_path);

            string directoryName = Path.GetFileNameWithoutExtension(zip_path);
            string parent = Path.GetDirectoryName(zip_path) ?? Directory.GetCurrentDirectory();
            string extractDir = Path.Combine(
                parent,
                $"{directoryName}_extracted_{Guid.NewGuid():N}");

            Directory.CreateDirectory(extractDir);
            ZipFile.ExtractToDirectory(zip_path, extractDir);

            return extractDir;
        }

        /// <summary>
        /// Recursively lists all files in a directory.
        /// </summary>
        /// <param name="directory">The directory to list files from.</param>
        /// <returns>A list of file paths.</returns>
        public List<string> list_files(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
                throw new ArgumentException("directory must be provided", nameof(directory));

            if (!Directory.Exists(directory))
                throw new DirectoryNotFoundException(directory);

            return new List<string>(Directory.GetFiles(directory, "*", SearchOption.AllDirectories));
        }

        /// <summary>
        /// Extracts text from a file based on its extension (.txt, .json, .pdf, .docx).
        /// </summary>
        /// <param name="file_path">The path to the file.</param>
        /// <returns>The extracted text content.</returns>
        public string process_file(string file_path)
        {
            var ext = Path.GetExtension(file_path).ToLowerInvariant();
            var text = "";

            if (ext == ".txt")
            {
                text = File.ReadAllText(file_path);
                _logger.LogInformation("Extracted text from {file_path}", file_path);
            }
            else if (ext == ".json")
            {
                using var document = JsonDocument.Parse(File.ReadAllText(file_path));
                text = JsonSerializer.Serialize(
                    document.RootElement,
                    new JsonSerializerOptions { WriteIndented = true });
                _logger.LogInformation("Extracted JSON from {file_path}", file_path);
            }
            else if (ext == ".pdf")
            {
                using var document = PdfDocument.Open(file_path);
                foreach (var page in document.GetPages())
                    text += page.Text + "\n";

                _logger.LogInformation("Extracted text from {file_path}", file_path);
            }
            else if (ext == ".docx")
            {
                using WordprocessingDocument wordDoc = WordprocessingDocument.Open(file_path, false);
                Body body = wordDoc.MainDocumentPart.Document.Body;
                text = body.InnerText;
            }
            else
            {
                _logger.LogWarning("Unsupported file type {ext} for file {file_path}", ext, file_path);
                throw new NotSupportedException($"File type {ext} is not supported");
            }

            return text;
        }

        #endregion

        #region Text Chunking

        /// <summary>
        /// Splits text into overlapping chunks of words.
        /// </summary>
        /// <param name="text">The text to chunk.</param>
        /// <param name="chunk_size">The number of words per chunk.</param>
        /// <param name="overlap">The number of overlapping words between chunks.</param>
        /// <returns>A list of text chunks.</returns>
        public List<string> chunk_text(string text, int chunk_size = 100, int overlap = 20)
        {
            var words = text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            var chunks = new List<string>();
            int i = 0;

            while (i < words.Length)
            {
                string chunk = string.Join(" ", words.Skip(i).Take(chunk_size));
                chunks.Add(chunk);
                i += chunk_size - overlap;
            }

            return chunks;
        }

        #endregion

        #region Metadata Assembly

        /// <summary>
        /// Processes a list of files and assembles chunk metadata for each file.
        /// </summary>
        /// <param name="file_paths">The list of file paths to process.</param>
        /// <returns>A list of metadata objects for each chunk.</returns>
        public List<Metadata> assemble_chunk_metadata(List<string> file_paths)
        {
            var metadataList = new List<Metadata>();

            foreach (var filePath in file_paths)
            {
                var text = process_file(filePath);

                if (!string.IsNullOrWhiteSpace(text))
                {
                    var chunks = chunk_text(text);
                    for (int idx = 0; idx < chunks.Count; idx++)
                    {
                        metadataList.Add(new Metadata
                        {
                            File = filePath,
                            ChunkIndex = idx,
                            ChunkText = chunks[idx]
                        });
                    }
                }
            }

            _logger.LogInformation(
                "In totaal zijn {ChunkCount} chunks aangemaakt uit {FileCount} bestanden.",
                metadataList.Count,
                file_paths.Count
            );

            return metadataList;
        }

        /// <summary>
        /// Assembles chunk metadata directly from a text string without file processing.
        /// </summary>
        /// <param name="text">The text to chunk.</param>
        /// <returns>A list of metadata objects for each chunk.</returns>
        public List<Metadata> assemble_chunk_metadata_from_text(string text)
        {
            var metadataList = new List<Metadata>();

            if (!string.IsNullOrWhiteSpace(text))
            {
                var chunks = chunk_text(text);
                for (int idx = 0; idx < chunks.Count; idx++)
                {
                    metadataList.Add(new Metadata
                    {
                        File = "N/A",
                        ChunkIndex = idx,
                        ChunkText = chunks[idx]
                    });
                }
            }

            _logger.LogInformation(
                "In totaal zijn {ChunkCount} chunks aangemaakt uit de tekst.",
                metadataList.Count
            );

            return metadataList;
        }

        #endregion

        #region Embeddings

        /// <summary>
        /// Generates random embeddings for a list of texts.
        /// </summary>
        /// <param name="texts">The texts to generate embeddings for.</param>
        /// <returns>A 2D array of embeddings.</returns>
        public float[][] GenerateEmbeddings(List<string> texts)
        {
            int dim = 384;
            var rnd = new Random();
            float[][] result = new float[texts.Count][];

            for (int i = 0; i < texts.Count; i++)
            {
                result[i] = new float[dim];
                for (int j = 0; j < dim; j++)
                    result[i][j] = (float)rnd.NextDouble();
            }

            return result;
        }

        /// <summary>
        /// Creates a Faiss index from chunk metadata and returns the index bundle, metadata map and embeddings.
        /// </summary>
        /// <param name="chunksMetadata">The list of chunk metadata to embed.</param>
        /// <returns>A tuple containing the Faiss index bundle, metadata map and embeddings.</returns>
        public (FaissIndexBundle bundle, Dictionary<long, Metadata> idToMetadata, float[][] embeddings) embed_chunks(List<Metadata> chunksMetadata)
        {
            if (chunksMetadata == null || chunksMetadata.Count == 0)
                return (null, new Dictionary<long, Metadata>(), null);

            var chunkTexts = chunksMetadata.Select(c => c.ChunkText).ToList();
            float[][] embeddings = GenerateEmbeddings(chunkTexts);
            int embedDim = embeddings[0].Length;

            var flatIndex = new IndexFlatL2(embedDim);
            var idMap = new IndexIDMap(flatIndex);
            var idToMetadata = new Dictionary<long, Metadata>();

            long[] ids = Enumerable.Range(0, embeddings.Length).Select(i => (long)i).ToArray();
            idMap.Add(embeddings, ids);

            for (int i = 0; i < embeddings.Length; i++)
                idToMetadata[i] = chunksMetadata[i];

            var bundle = new FaissIndexBundle(flatIndex, idMap);
            return (bundle, idToMetadata, embeddings);
        }

        public string ExtractText(string filePath)
        {
            if (Directory.Exists(filePath))
                return ExtractTextFromFiles(list_files(filePath));

            if (!File.Exists(filePath))
                throw new FileNotFoundException("File or directory not found.", filePath);

            string extension = Path.GetExtension(filePath).ToLowerInvariant();

            if (extension == ".zip")
                return ExtractTextFromZip(filePath);

            return process_file(filePath);
        }

        private string ExtractTextFromZip(string zipPath)
        {
            var extractionDirectory = extract_zip(zipPath);
            try
            {
                return ExtractTextFromFiles(list_files(extractionDirectory));
            }
            finally
            {
                Directory.Delete(extractionDirectory, recursive: true);
            }
        }

        private string ExtractTextFromFiles(IEnumerable<string> filePaths)
        {
            return string.Join(
                Environment.NewLine + Environment.NewLine,
                filePaths.Select(filePath =>
                    $"FILE: {Path.GetFileName(filePath)}{Environment.NewLine}" +
                    (Path.GetExtension(filePath).Equals(".zip", StringComparison.OrdinalIgnoreCase)
                        ? ExtractTextFromZip(filePath)
                        : process_file(filePath))));
        }

        public async Task<string> SaveEmbeddingsAsync(
            string text,
            string outputDirectory,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // 1. Maak chunks van de projecttekst
            var metadata = assemble_chunk_metadata_from_text(text);

            if (metadata.Count == 0)
                return string.Empty;

            cancellationToken.ThrowIfCancellationRequested();

            // 2. Genereer embeddings
            var (bundle, idToMetadata, embeddings) = embed_chunks(metadata);

            if (embeddings == null || embeddings.Length == 0)
                return string.Empty;

            try
            {
                // 3. Maak de outputdirectory
                Directory.CreateDirectory(outputDirectory);

                // 4. Sla embeddings op
                string embeddingsPath = Path.Combine(
                    outputDirectory,
                    "index_embeddings.bin"
                );

                using (var ms = new MemoryStream())
                using (var bw = new BinaryWriter(ms))
                {
                    foreach (var vector in embeddings)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        foreach (var value in vector)
                            bw.Write(value);
                    }

                    await File.WriteAllBytesAsync(
                        embeddingsPath,
                        ms.ToArray(),
                        cancellationToken
                    );
                }

                // 5. Sla metadata op
                string metadataPath = Path.Combine(
                    outputDirectory,
                    "index_metadata.json"
                );

                await File.WriteAllTextAsync(
                    metadataPath,
                    System.Text.Json.JsonSerializer.Serialize(idToMetadata),
                    cancellationToken
                );

                return outputDirectory;
            }
            finally
            {
                // 6. Ruim de tijdelijke FAISS-index op
                bundle?.Dispose();
            }
        }

        #endregion
    }
}
