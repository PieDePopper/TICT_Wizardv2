using System.Runtime.Serialization;
using Microsoft.VisualStudio.Extensibility.UI;
using TICT_Wizardv2.Services.ChatService;
using TICT_Wizardv2.Services.ProjectService;
using TICT_Wizardv2.Workers;

namespace TICT_Wizardv2.Models.ViewModels
{
    [DataContract]
    internal class ChatViewModel : NotifyPropertyChangedObject
    {
        private readonly IProjectService _projectService;
        private readonly IChatService _chatService;
        private readonly BackGroundWorker _backgroundWorker;
        private string _status = "Project en kennisbank worden in de achtergrond geïndexeerd.";
        private string _message = string.Empty;
        private string _chatHistory = string.Empty;
        private string _openingQuestion = string.Empty;
        private string _chatDisplayText = "Nog geen berichten. Stel een vraag om te beginnen.";
        private bool _isSending;
        private bool _isIndexing;
        private bool _canSend;
        private bool _canReindex = true;
        private bool _isInputEnabled = true;

        public ChatViewModel(
            IProjectService projectService,
            IChatService chatService,
            BackGroundWorker backgroundWorker)
        {
            _projectService = projectService;
            _chatService = chatService;
            _backgroundWorker = backgroundWorker;

            ReindexCommand = new AsyncCommand(async (parameter, context, cancellationToken) =>
            {
                if (_isIndexing)
                    return;

                IsIndexing = true;
                Status = "Project en kennisbank worden geïndexeerd...";
                try
                {
                    await _backgroundWorker.ReindexNowAsync(cancellationToken);
                    Status = "Indexeren voltooid.";
                }
                catch (Exception exception)
                {
                    Status = $"Indexeren mislukt: {exception.Message}";
                }
                finally
                {
                    IsIndexing = false;
                }
            });

            ClearChatCommand = new AsyncCommand(async (parameter, context, cancellationToken) =>
            {
                if (_isSending)
                    return;

                ChatHistory = string.Empty;
                ChatDisplayText = "Nog geen berichten. TICT stelt een ethische startvraag...";
                await InitializeAsync(cancellationToken);
            });

            SendMessageCommand = new AsyncCommand(async (parameter, context, cancellationToken) =>
            {
                var userMessage = Message.Trim();
                if (string.IsNullOrWhiteSpace(userMessage) || _isSending)
                    return;

                IsSending = true;
                var previousChatHistory = ChatHistory;
                Message = string.Empty;
                AppendChatLine($"U: {userMessage}");
                Status = "Context zoeken en een kort antwoord voorbereiden...";

                try
                {
                    var relevantContext = await _projectService.GetRelevantContextAsync(
                        userMessage,
                        cancellationToken,
                        topN: 1);
                    var conversationHistory = string.IsNullOrWhiteSpace(_openingQuestion)
                        ? previousChatHistory
                        : $"Ethische openingsvraag van TICT: {_openingQuestion}{Environment.NewLine}{Environment.NewLine}{previousChatHistory}";
                    var answer = await _chatService.SendQuestionAsync(
                        new Question { Id = Guid.NewGuid(), Value = userMessage },
                        relevantContext,
                        conversationHistory,
                        cancellationToken,
                        useFastModel: true);
                    AppendChatLine($"TICT: {answer.Value}");
                    Status = "Klaar voor een nieuwe vraag.";
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    Message = userMessage;
                    Status = "Bericht geannuleerd.";
                }
                catch (Exception exception)
                {
                    AppendChatLine($"TICT: Error: {exception.Message}");
                    Message = userMessage;
                    Status = "Bericht kon niet worden verzonden.";
                }
                finally
                {
                    IsSending = false;
                }
            });
        }

        public async Task InitializeAsync(CancellationToken cancellationToken = default)
        {
            Status = "De achtergrondworker maakt een ethische openingsvraag...";
            try
            {
                _openingQuestion = await _backgroundWorker.GetEthicalOpeningQuestionAsync(cancellationToken);
                AppendChatLine($"TICT — ethische reflectievraag: {_openingQuestion}");
                Status = "Denk na over de ethische vraag en reageer in de chat.";
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                Status = "De ethische openingsvraag is geannuleerd.";
            }
            catch (Exception exception)
            {
                Status = $"De ethische openingsvraag kon niet worden gemaakt: {exception.Message}";
            }
        }

        private void AppendChatLine(string line)
        {
            ChatHistory = string.IsNullOrEmpty(ChatHistory)
                ? line
                : $"{ChatHistory}{Environment.NewLine}{Environment.NewLine}{line}";
            ChatDisplayText = ChatHistory;
        }

        [DataMember]
        public AsyncCommand ReindexCommand { get; }

        [DataMember]
        public AsyncCommand SendMessageCommand { get; }

        [DataMember]
        public AsyncCommand ClearChatCommand { get; }

        [DataMember]
        public string Message
        {
            get => _message;
            set
            {
                if (SetProperty(ref _message, value))
                    CanSend = !string.IsNullOrWhiteSpace(value) && !IsSending;
            }
        }

        [DataMember]
        public string ChatHistory
        {
            get => _chatHistory;
            private set => SetProperty(ref _chatHistory, value);
        }

        [DataMember]
        public string ChatDisplayText
        {
            get => _chatDisplayText;
            private set => SetProperty(ref _chatDisplayText, value);
        }

        [DataMember]
        public bool IsSending
        {
            get => _isSending;
            private set
            {
                if (SetProperty(ref _isSending, value))
                {
                    CanSend = !string.IsNullOrWhiteSpace(Message) && !value;
                    IsInputEnabled = !value;
                }
            }
        }

        [DataMember]
        public bool IsIndexing
        {
            get => _isIndexing;
            private set
            {
                if (SetProperty(ref _isIndexing, value))
                    CanReindex = !value;
            }
        }

        [DataMember]
        public bool CanReindex
        {
            get => _canReindex;
            private set => SetProperty(ref _canReindex, value);
        }

        [DataMember]
        public bool IsInputEnabled
        {
            get => _isInputEnabled;
            private set => SetProperty(ref _isInputEnabled, value);
        }

        [DataMember]
        public bool CanSend
        {
            get => _canSend;
            private set => SetProperty(ref _canSend, value);
        }

        [DataMember]
        public string Status
        {
            get => _status;
            private set => SetProperty(ref _status, value);
        }
    }
}
