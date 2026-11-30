
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.ToolWindows;
using Microsoft.VisualStudio.RpcContracts.RemoteUI;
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

            var embeddingService = new EmbeddingService(
                NullLogger<EmbeddingService>.Instance);

            content = new ChatWindow(
                new ProjectService(Extensibility, embeddingService, dbContext));

            var workerDbContext = new ApplicationDbContext(options);
            backgroundWorker = new BackGroundWorker(
                new ProjectService(Extensibility, embeddingService, workerDbContext),
                workerDbContext,
                NullLogger<BackGroundWorker>.Instance);
            backgroundWorker.Start();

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
            }

            base.Dispose(disposing);
        }
    }
}
