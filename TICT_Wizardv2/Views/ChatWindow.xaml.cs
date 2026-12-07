using Microsoft.VisualStudio.Extensibility.UI;
using TICT_Wizardv2.Models.ViewModels;
using TICT_Wizardv2.Services.ChatService;
using TICT_Wizardv2.Services.ProjectService;
using TICT_Wizardv2.Workers;

namespace TICT_Wizardv2.Views
{
    internal class ChatWindow : RemoteUserControl
    {
        public ChatWindow(
            IProjectService projectService,
            IChatService chatService,
            BackGroundWorker backgroundWorker)
            : base(dataContext: new ChatViewModel(projectService, chatService, backgroundWorker))
        {
        }
    }
}
