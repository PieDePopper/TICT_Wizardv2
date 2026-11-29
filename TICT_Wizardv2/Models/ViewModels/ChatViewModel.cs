using System.Runtime.Serialization;
using Microsoft.VisualStudio.Extensibility.UI;
using TICT_Wizardv2.Services.ProjectService;

namespace TICT_Wizardv2.Models.ViewModels
{
    [DataContract]
    internal class ChatViewModel : NotifyPropertyChangedObject
    {
        private readonly IProjectService _projectService;
        private string _status = "Ask me anything about your code or project.";

        public ChatViewModel(IProjectService projectService)
        {
            _projectService = projectService;
            ReadSolutionCommand = new AsyncCommand(async (parameter, context, cancellationToken) =>
            {
                Status = "Solution lezen...";

                try
                {
                    var outputPath = await _projectService.ReadSolutionAsync(cancellationToken);
                    Status = $"Solution opgeslagen in: {outputPath}";
                }
                catch (Exception exception)
                {
                    Status = $"Solution lezen mislukt: {exception.Message}";
                }
            });
        }

        [DataMember]
        public AsyncCommand ReadSolutionCommand { get; }

        [DataMember]
        public string Status
        {
            get => _status;
            private set => SetProperty(ref _status, value);
        }

    }
}
