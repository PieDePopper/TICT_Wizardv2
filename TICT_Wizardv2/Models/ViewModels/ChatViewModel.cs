using System.Collections.ObjectModel;
using System.Runtime.Serialization;
using System.Windows;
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
        private int _chatGeneration;
        private bool _isSending;
        private bool _isIndexing;
        private bool _canSend;
        private bool _canReindex = true;
        private bool _isInputEnabled = true;

        [DataMember]
        public string LogoSource { get; }

        public ChatViewModel(
            IProjectService projectService,
            IChatService chatService,
            BackGroundWorker backgroundWorker)
        {
            _projectService = projectService;
            _chatService = chatService;
            _backgroundWorker = backgroundWorker;
            _backgroundWorker.EthicalOpeningQuestionGenerated += OnEthicalOpeningQuestionGenerated;

            var assemblyDirectory = Path.GetDirectoryName(typeof(ChatViewModel).Assembly.Location)
                ?? AppContext.BaseDirectory;
            var logoPath = Path.Combine(assemblyDirectory, "Images", "tict.png");
            LogoSource = new Uri(logoPath).AbsoluteUri;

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

                _chatGeneration++;
                _openingQuestion = string.Empty;
                ChatHistory = string.Empty;
                Messages.Clear();
                Status = "Gesprek gewist.";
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
                    var answer = await _chatService.SendQuestionAsync(
                        new Question { Id = Guid.NewGuid(), Value = userMessage },
                        relevantContext,
                        previousChatHistory,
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
            var chatGeneration = _chatGeneration;
            Status = "De achtergrondworker maakt een ethische openingsvraag...";
            try
            {
                var openingQuestion = await _backgroundWorker.GetEthicalOpeningQuestionAsync(cancellationToken);
                if (chatGeneration != _chatGeneration)
                    return;

                _openingQuestion = openingQuestion;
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

        private void OnEthicalOpeningQuestionGenerated(string question)
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is not null && !dispatcher.CheckAccess())
            {
                _ = dispatcher.BeginInvoke(new Action(() => AppendOpeningQuestion(question)));
                return;
            }

            AppendOpeningQuestion(question);
        }

        private void AppendOpeningQuestion(string question)
        {
            _openingQuestion = question;
            AppendChatLine($"TICT — ethische reflectievraag: {question}");
            Status = "Denk na over de ethische vraag en reageer in de chat.";
        }

        private void AppendChatLine(string line)
        {
            ChatHistory = string.IsNullOrEmpty(ChatHistory)
                ? line
                : $"{ChatHistory}{Environment.NewLine}{Environment.NewLine}{line}";

            var isUser = line.StartsWith("U:", StringComparison.Ordinal);
            var sender = isUser ? "Jij" : "TICT";
            var separatorIndex = line.IndexOf(':');
            var text = separatorIndex >= 0
                ? line[(separatorIndex + 1)..].Trim()
                : line.StartsWith("TICT —", StringComparison.Ordinal)
                    ? line[6..].Trim()
                    : line;
            Messages.Add(new ChatMessageViewModel(
                sender,
                text,
                isUser ? HorizontalAlignment.Right : HorizontalAlignment.Left));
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
        public ObservableCollection<ChatMessageViewModel> Messages { get; } = new();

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

    [DataContract]
    internal sealed class ChatMessageViewModel
    {
        public ChatMessageViewModel(string sender, string text, HorizontalAlignment alignment)
        {
            Sender = sender;
            Text = text;
            Alignment = alignment;
        }

        [DataMember]
        public string Sender { get; }

        [DataMember]
        public string Text { get; }

        [DataMember]
        public HorizontalAlignment Alignment { get; }
    }
}
