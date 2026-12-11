using Microsoft.VisualStudio.Extensibility.UI;
using TICT_Wizardv2.Models.ViewModels;
using TICT_Wizardv2.Services.ChatService;
using TICT_Wizardv2.Services.ProjectService;
using TICT_Wizardv2.Workers;

namespace TICT_Wizardv2.Views
{
    internal class ChatWindow : RemoteUserControl
    {
        private readonly ChatViewModel _viewModel;

        public ChatWindow(
            IProjectService projectService,
            IChatService chatService,
            BackGroundWorker backgroundWorker)
            : this(new ChatViewModel(projectService, chatService, backgroundWorker))
        {
        }

        private ChatWindow(ChatViewModel viewModel)
            : base(dataContext: viewModel)
        {
            _viewModel = viewModel;
        }

        public Task InitializeAsync(CancellationToken cancellationToken = default) =>
            _viewModel.InitializeAsync(cancellationToken);
    }
}
