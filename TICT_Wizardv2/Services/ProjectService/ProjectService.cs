using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.ProjectSystem.Query;
using TICT_Wizardv2.Services.EmbeddingService;
using TICT_Wizardv2.Services.AIService;
using TICT_Wizardv2.Data;
using System.Text;

namespace TICT_Wizardv2.Services.ProjectService
{
    public class ProjectService : IProjectService
    {
        private static readonly HashSet<string> IndexableProjectExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".cs", ".xaml", ".csproj", ".sln", ".slnx", ".props", ".targets",
            ".json", ".xml", ".config", ".md", ".txt", ".yml", ".yaml",
            ".razor", ".html", ".css", ".js", ".ts", ".py", ".java", ".sql",
            ".ps1", ".resx", ".vb", ".fs", ".fsproj", ".editorconfig"
        };

        private static readonly HashSet<string> ExcludedProjectDirectories = new(StringComparer.OrdinalIgnoreCase)
        {
            "bin", "obj", ".git", ".vs", ".idea", "node_modules", "packages", "TestResults", "MetaData"
        };

        private readonly VisualStudioExtensibility _extensibility;
        private readonly IEmbeddingService _embeddingService;
        private readonly IAIService _aiService;
        private readonly ApplicationDbContext _dbContext;

        internal ProjectService(
            VisualStudioExtensibility extensibility,
            IEmbeddingService embeddingService,
            IAIService aiService,
            ApplicationDbContext dbContext)
        {
            _extensibility = extensibility;
            _embeddingService = embeddingService;
            _aiService = aiService;
            _dbContext = dbContext;
        }

        public async Task<string> ReadSolutionAsync(CancellationToken cancellationToken = default)
        {
            var workspaces = _extensibility.Workspaces();
            var projects = await workspaces.QueryProjectsAsync(
                project => project
                    .With(project => project.Name)
                    .With(project => project.Files.With(file => file.Path)),
                cancellationToken);
            var solutionPath = await GetSolutionPathAsync(cancellationToken);

            var result = new StringBuilder();
            result.AppendLine($"Solution: {solutionPath}");

            var indexedFileCount = 0;
            foreach (var project in projects)
            {
                cancellationToken.ThrowIfCancellationRequested();
                result.AppendLine($"Project: {project.Name}");

                foreach (var file in project.Files)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (string.IsNullOrWhiteSpace(file.Path) ||
                        !File.Exists(file.Path) ||
                        !ShouldIndexProjectFile(file.Path))
                    {
                        continue;
                    }

                    result.AppendLine();
                    indexedFileCount++;
                    result.AppendLine($"FILE: {file.Path}");
                    result.AppendLine("--------------------------------");
                    result.AppendLine(await File.ReadAllTextAsync(file.Path, cancellationToken));
                }
            }

            var solutionDirectory = Path.GetDirectoryName(solutionPath)
                ?? throw new InvalidOperationException(
                    "The open solution directory could not be determined.");
            var projectMetadataDirectory = Path.Combine(
                solutionDirectory,
                "MetaData",
                "Projects"
            );

            Directory.CreateDirectory(projectMetadataDirectory);

            var solutionName = Path.GetFileNameWithoutExtension(solutionPath);

            var outputPath = Path.Combine(
                projectMetadataDirectory,
                $"{solutionName}.txt"
            );

            await File.WriteAllTextAsync(
                outputPath,
                result.ToString(),
                cancellationToken
            );
            if (indexedFileCount == 0)
                throw new InvalidOperationException("No supported source files were found to index.");

            var embeddedFilePath = await EmbedProjectFiles(outputPath, cancellationToken, solutionName);

            return embeddedFilePath;
        }

        private static bool ShouldIndexProjectFile(string filePath)
        {
            if (!IndexableProjectExtensions.Contains(Path.GetExtension(filePath)))
                return false;

            var pathSegments = filePath.Split(
                new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                StringSplitOptions.RemoveEmptyEntries);
            return !pathSegments.Any(ExcludedProjectDirectories.Contains);
        }

        private async Task<string> EmbedProjectFiles(
            string filePath,
            CancellationToken cancellationToken,
            string solutionName)
        {
            // 1. Lees de tekst uit het gegenereerde projectbestand
            var text = _embeddingService.ExtractText(filePath);

            if (string.IsNullOrWhiteSpace(text))
                throw new InvalidOperationException(
                    "Er is geen tekst gevonden om te embedden.");

            // 2. Maak een aparte map voor deze solution
            var projectMetadataDirectory = Path.GetDirectoryName(filePath)
                ?? throw new InvalidOperationException(
                    "The project metadata directory could not be determined.");
            var embeddingDirectory = Path.Combine(
                projectMetadataDirectory,
                solutionName
            );

            // 3. Genereer en sla embeddings op
            var embeddingPath = await _embeddingService.SaveEmbeddingsAsync(
                text,
                embeddingDirectory,
                cancellationToken
            );

            var project = await _dbContext.Projects
                .FirstOrDefaultAsync(
                    item => item.Title == solutionName,
                    cancellationToken);

            if (project is not null)
            {
                project.FilePath = embeddingPath;
                project.UploadedAt = DateTime.Now;
            }
            else
            {
                _dbContext.Projects.Add(new Models.Project
                {
                    Id = Guid.NewGuid(),
                    Title = solutionName,
                    FilePath = embeddingPath,
                    UploadedAt = DateTime.Now
                });
            }

            await _dbContext.SaveChangesAsync(cancellationToken);

            return embeddingPath;
        }

        private async Task<string> GetSolutionPathAsync(CancellationToken cancellationToken)
        {
            var workspaces = _extensibility.Workspaces();
            var solutions = await workspaces.QuerySolutionAsync(
                solution => solution.With(solution => solution.Path),
                cancellationToken);
            var solutionPath = solutions.FirstOrDefault()?.Path;
            if (!string.IsNullOrWhiteSpace(solutionPath))
                return solutionPath;

            var projects = await workspaces.QueryProjectsAsync(
                project => project
                    .With(project => project.Path)
                    .With(project => project.Files.With(file => file.Path)),
                cancellationToken);

            foreach (var projectPath in projects
                .Select(project => project.Path)
                .Where(path => !string.IsNullOrWhiteSpace(path)))
            {
                var directory = Directory.Exists(projectPath)
                    ? projectPath
                    : Path.GetDirectoryName(projectPath);

                while (!string.IsNullOrEmpty(directory))
                {
                    var solutionFile = Directory
                        .EnumerateFiles(directory, "*.slnx", SearchOption.TopDirectoryOnly)
                        .Concat(Directory.EnumerateFiles(directory, "*.sln", SearchOption.TopDirectoryOnly))
                        .FirstOrDefault();

                    if (solutionFile is not null)
                        return solutionFile;

                    directory = Directory.GetParent(directory)?.FullName;
                }
            }

            throw new InvalidOperationException(
                "Visual Studio did not provide a solution path, and no .sln or .slnx file was found above the loaded project paths.");
        }

        public async Task<string> GetRelevantContextAsync(
            string question,
            CancellationToken cancellationToken = default)
        {
            var solutionPath = await GetSolutionPathAsync(cancellationToken);
            var solutionName = Path.GetFileNameWithoutExtension(solutionPath);
            var project = await _dbContext.Projects
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.Title == solutionName, cancellationToken)
                ?? throw new InvalidOperationException(
                    $"Project '{solutionName}' has not been indexed yet. Wait for the background indexer or re-index it.");

            var knowledgebase = await _dbContext.Knowledgebases
                .AsNoTracking()
                .OrderByDescending(item => item.UploadedAt)
                .FirstOrDefaultAsync(cancellationToken);

            var relevantChunks = await _aiService.GetRelevantChunksAsync(
                question,
                project.FilePath,
                knowledgebase?.FilePath ?? string.Empty,
                topN: 3,
                cancellationToken: cancellationToken);

            var context = new StringBuilder();
            foreach (var chunk in relevantChunks)
            {
                context.AppendLine($"Source: {chunk.File}, chunk {chunk.ChunkIndex}");
                context.AppendLine(chunk.ChunkText);
                context.AppendLine();
            }

            return context.ToString();
        }

        public async Task<string> ReadKnowledgebaseAsync(CancellationToken cancellationToken = default)
        {
            var knowledgebaseDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "source",
                "repos",
                "TICT_Wizardv2",
                "TICT_Wizardv2",
                "MetaData",
                "KB");
            var uploadDirectory = Path.Combine(knowledgebaseDirectory, "Upload");
            var embeddingDirectory = Path.Combine(knowledgebaseDirectory, "Embedded");

            if (!Directory.Exists(uploadDirectory))
                throw new DirectoryNotFoundException(
                    $"Knowledgebase upload directory was not found: {uploadDirectory}");

            Directory.CreateDirectory(embeddingDirectory);

            var text = _embeddingService.ExtractText(uploadDirectory);
            if (string.IsNullOrWhiteSpace(text))
                throw new InvalidOperationException(
                    $"No supported documents were found in the upload directory: {uploadDirectory}");

            var embeddingPath = await _embeddingService.SaveEmbeddingsAsync(
                text,
                embeddingDirectory,
                cancellationToken
            );

            var knowledgebase = await _dbContext.Knowledgebases
                .FirstOrDefaultAsync(
                    item => item.FilePath == embeddingPath,
                    cancellationToken);

            if (knowledgebase is not null)
            {
                knowledgebase.FilePath = embeddingPath;
                knowledgebase.UploadedAt = DateTime.Now;
            }
            else
            {
                _dbContext.Knowledgebases.Add(new Models.Knowledgebase
                {
                    Id = Guid.NewGuid(),
                    FilePath = embeddingPath,
                    Title = Path.GetFileName(uploadDirectory),
                    UploadedAt = DateTime.Now
                });
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
            return embeddingPath;
        }
    }
}
