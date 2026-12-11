
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.ToolWindows;
using Microsoft.VisualStudio.Extensibility.Shell;
using Microsoft.VisualStudio.RpcContracts.RemoteUI;
using TICT_Wizardv2.Services.AIService;
using TICT_Wizardv2.Services.ChatService;
using TICT_Wizardv2.Services.EmbeddingService;
using TICT_Wizardv2.Services.ProjectService;
using TICT_Wizardv2.Views;
using TICT_Wizardv2.Data;
using TICT_Wizardv2.Workers;

namespace TICT_Wizardv2.Commands
{
    [VisualStudioContribution]
    public class ChatToolWindow : ToolWindow
    {
        private ChatWindow? content;
        private ApplicationDbContext? dbContext;
        private BackGroundWorker? backgroundWorker;
        private HttpClient? httpClient;

        public ChatToolWindow()
        {
            Title = "TICT Chatbot";
        }

        public override ToolWindowConfiguration ToolWindowConfiguration => new()
        {
            Placement = ToolWindowPlacement.DocumentWell,
        };

        public override Task InitializeAsync(
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var options =
                new DbContextOptionsBuilder<ApplicationDbContext>()
                    .UseSqlServer(
                        "Server=(localdb)\\MSSQLLocalDB;" +
                        "Database=TICT_WizardV2;" +
                        "Trusted_Connection=True;" +
                        "TrustServerCertificate=True;")
                    .Options;

            dbContext = new ApplicationDbContext(options);

            var provider = dbContext.Database.ProviderName;

            if (provider != "Microsoft.EntityFrameworkCore.SqlServer")
            {
                throw new InvalidOperationException(
                    $"Verkeerde databaseprovider: {provider ?? "null"}");
            }

            httpClient = new HttpClient
            {
                BaseAddress = new Uri("http://localhost:11434/"),
                Timeout = TimeSpan.FromMinutes(5)
            };
            var aiService = new AIService(httpClient);
            var chatService = new ChatService(aiService);
            var embeddingService = new EmbeddingService(
                NullLogger<EmbeddingService>.Instance);
            var projectService = new ProjectService(
                Extensibility,
                embeddingService,
                aiService,
                dbContext);

            var workerDbContext = new ApplicationDbContext(options);
            backgroundWorker = new BackGroundWorker(
                new ProjectService(Extensibility, embeddingService, aiService, workerDbContext),
                chatService,
                (question, token) => Extensibility.Shell().ShowPromptAsync(
                    $"TICT | ETHISCH DENKMOMENT\n\n" +
                    $"{question}\n\n" +
                    "Er is niet één goed antwoord. Denk aan wie geraakt wordt, welke waarden botsen en waarom je die afweging maakt.",
                    PromptOptions.OK,
                    token),
                workerDbContext,
                NullLogger<BackGroundWorker>.Instance);
            backgroundWorker.Start();

            content = new ChatWindow(projectService, chatService, backgroundWorker);
            _ = content.InitializeAsync(CancellationToken.None);
            return Task.CompletedTask;
        }

        public override Task<IRemoteUserControl> GetContentAsync(
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IRemoteUserControl>(
                content ?? throw new InvalidOperationException(
                    "Chat window content has not been initialized."));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                backgroundWorker?.Dispose();
                content?.Dispose();
                dbContext?.Dispose();
                httpClient?.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
