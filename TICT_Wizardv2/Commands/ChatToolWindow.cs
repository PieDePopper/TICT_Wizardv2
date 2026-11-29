
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.ToolWindows;
using Microsoft.VisualStudio.RpcContracts.RemoteUI;
using TICT_Wizardv2.Services.EmbeddingService;
using TICT_Wizardv2.Services.ProjectService;
using TICT_Wizardv2.Views;
using TICT_Wizardv2.Data;

namespace TICT_Wizardv2.Commands
{
    [VisualStudioContribution]
    public class ChatToolWindow : ToolWindow
    {
        private ChatWindow? content;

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

            var options =
                new DbContextOptionsBuilder<ApplicationDbContext>()
                    .UseSqlServer(
                        "Server=(localdb)\\MSSQLLocalDB;" +
                        "Database=TICT_WizardV2;" +
                        "Trusted_Connection=True;" +
                        "TrustServerCertificate=True;")
                    .Options;

            var dbContext = new ApplicationDbContext(options);

            var provider = dbContext.Database.ProviderName;

            if (provider != "Microsoft.EntityFrameworkCore.SqlServer")
            {
                throw new InvalidOperationException(
                    $"Verkeerde databaseprovider: {provider ?? "null"}");
            }

            content = new ChatWindow(
                new ProjectService(
                    Extensibility,
                    new EmbeddingService(
                        NullLogger<EmbeddingService>.Instance),
                    dbContext
                )
            );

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
                content?.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
