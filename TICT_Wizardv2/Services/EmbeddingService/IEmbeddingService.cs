using System;
using System.Collections.Generic;
using System.Text;
using TICT_Wizardv2.Models;

namespace TICT_Wizardv2.Services.EmbeddingService
{
    public interface IEmbeddingService
    {
        /// <summary>Extracts a ZIP file to a directory with the same name.</summary>
        string extract_zip(string zip_path);

        /// <summary>Recursively lists all files in a directory.</summary>
        List<string> list_files(string directory);

        /// <summary>Extracts text from a file based on its extension (.txt, .pdf, .docx).</summary>
        string process_file(string file_path);

        /// <summary>Splits text into overlapping chunks of words.</summary>
        List<string> chunk_text(string text, int chunk_size, int overlap);

        /// <summary>Processes a list of files and assembles chunk metadata for each file.</summary>
        List<Metadata> assemble_chunk_metadata(List<string> file_paths);

        /// <summary>Assembles chunk metadata directly from a text string without file processing.</summary>
        List<Metadata> assemble_chunk_metadata_from_text(string text);

        /// <summary>Generates random embeddings for a list of texts.</summary>
        float[][] GenerateEmbeddings(List<string> texts);

        /// <summary>Creates a Faiss index from chunk metadata and returns the index bundle, metadata map and embeddings.</summary>
        (FaissIndexBundle bundle, Dictionary<long, Metadata> idToMetadata, float[][] embeddings) embed_chunks(List<Metadata> chunksMetadata);

        /// <summary>Extracts text from a supported file, directory, or ZIP archive. Supported files include TXT, JSON, PDF, and DOCX.</summary>
        string ExtractText(string filePath);

        /// <summary>Processes embeddings from text and saves them to disk under Metadata/{type}/{assessmentId}. Returns the folder path.</summary>
        Task<string> SaveEmbeddingsAsync(
            string text,
            string outputDirectory,
            CancellationToken cancellationToken = default
        );
    }
}