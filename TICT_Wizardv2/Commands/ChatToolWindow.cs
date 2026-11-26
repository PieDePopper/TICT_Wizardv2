using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.ToolWindows;
using Microsoft.VisualStudio.RpcContracts.RemoteUI;
using TICT_Wizardv2.Views;

namespace TICT_Wizardv2.Commands
{
    [VisualStudioContribution]
    internal class ChatToolWindow : ToolWindow
    {
        private readonly ChatWindow content = new();

        public ChatToolWindow(
            VisualStudioExtensibility extensibility)
            : base(extensibility)
        {
            Title = "TICT Chatbot";
        }

        public override ToolWindowConfiguration ToolWindowConfiguration => new()
        {
            Placement = ToolWindowPlacement.DocumentWell,
        };

        public override Task<IRemoteUserControl> GetContentAsync(
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IRemoteUserControl>(content);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                content.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}

