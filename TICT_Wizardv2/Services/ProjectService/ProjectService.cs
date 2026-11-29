using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.ProjectSystem.Query;
using TICT_Wizardv2.Services.EmbeddingService;
using TICT_Wizardv2.Data;
using System.Text;

namespace TICT_Wizardv2.Services.ProjectService
{
    public class ProjectService : IProjectService
    {
        private readonly VisualStudioExtensibility _extensibility;
        private readonly IEmbeddingService _embeddingService;
        private readonly ApplicationDbContext _dbContext;

        public ProjectService(VisualStudioExtensibility extensibility, IEmbeddingService embeddingService, ApplicationDbContext dbContext)
        {
            _extensibility = extensibility;
            _embeddingService = embeddingService;
            _dbContext = dbContext;
        }

        public async Task<string> ReadSolutionAsync(CancellationToken cancellationToken = default)
        {
            var workspaces = _extensibility.Workspaces();
            var solutions = await workspaces.QuerySolutionAsync(
                solution => solution.With(solution => solution.Path),
                cancellationToken);
            var solutionPath = solutions.FirstOrDefault()?.Path;

            if (string.IsNullOrEmpty(solutionPath))
                throw new InvalidOperationException("No solution is currently open.");

            var projects = await workspaces.QueryProjectsAsync(
                project => project
                    .With(project => project.Name)
                    .With(project => project.Files.With(file => file.Path)),
                cancellationToken);

            var result = new StringBuilder();
            result.AppendLine($"Solution: {solutionPath}");

            foreach (var project in projects)
            {
                cancellationToken.ThrowIfCancellationRequested();
                result.AppendLine($"Project: {project.Name}");

                foreach (var file in project.Files)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (string.IsNullOrEmpty(file.Path) || !File.Exists(file.Path))
                        continue;

                    result.AppendLine();
                    result.AppendLine($"FILE: {file.Path}");
                    result.AppendLine("--------------------------------");
                    result.AppendLine(await File.ReadAllTextAsync(file.Path, cancellationToken));
                }
            }

            var extensionDirectory = Path.GetDirectoryName(
                typeof(ProjectService).Assembly.Location
            );

            var projectMetadataDirectory = Path.Combine(
                extensionDirectory!,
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

            var embeddedFilePath = await EmbedProjectFiles(outputPath, cancellationToken, solutionName);

            return embeddedFilePath;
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
            var extensionDirectory = Path.GetDirectoryName(
                typeof(ProjectService).Assembly.Location
            )!;

            var embeddingDirectory = Path.Combine(
                extensionDirectory,
                "MetaData",
                "Projects",
                solutionName
            );

            // 3. Genereer en sla embeddings op
            var embeddingPath = await _embeddingService.SaveEmbeddingsAsync(
                text,
                embeddingDirectory,
                cancellationToken
            );

            if (_dbContext.Projects.Any(p => p.Title == solutionName))
            {
                _dbContext.Projects.Update(new Models.Project
                {
                    Id = _dbContext.Projects.First(p => p.Title == solutionName).Id,
                    Title = solutionName,
                    FilePath = embeddingPath,
                    UploadedAt = DateTime.Now
                });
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
    }
}
