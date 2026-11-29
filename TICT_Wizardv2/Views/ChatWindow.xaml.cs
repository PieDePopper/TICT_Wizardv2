using Microsoft.VisualStudio.Extensibility.UI;
using TICT_Wizardv2.Models.ViewModels;
using TICT_Wizardv2.Services.ProjectService;

namespace TICT_Wizardv2.Views
{
    internal class ChatWindow : RemoteUserControl
    {
        public ChatWindow(IProjectService projectService)
            : base(dataContext: new ChatViewModel(projectService))
        {
        }
    }
}
