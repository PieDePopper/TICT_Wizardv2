using Microsoft.Extensions.Logging;
using TICT_Wizardv2.Data;
using TICT_Wizardv2.Models;
using TICT_Wizardv2.Services.ChatService;
using TICT_Wizardv2.Services.ProjectService;

namespace TICT_Wizardv2.Workers
{
    public sealed class BackGroundWorker : IDisposable
    {
        private readonly IProjectService _projectService;
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<BackGroundWorker> _logger;
        private readonly IChatService _chatService;
        private readonly Func<string, CancellationToken, Task> _showEthicalQuestionPopupAsync;
        private readonly CancellationTokenSource _cancellationTokenSource = new();
        private readonly SemaphoreSlim _reindexLock = new(1, 1);
        private readonly TaskCompletionSource<string> _ethicalQuestionCompletion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private Task? _runTask;

        internal BackGroundWorker(
            IProjectService projectService,
            IChatService chatService,
            Func<string, CancellationToken, Task> showEthicalQuestionPopupAsync,
            ApplicationDbContext dbContext,
            ILogger<BackGroundWorker> logger)
        {
            _projectService = projectService;
            _chatService = chatService;
            _showEthicalQuestionPopupAsync = showEthicalQuestionPopupAsync;
            _dbContext = dbContext;
            _logger = logger;
        }

        public void Start()
        {
            if (_runTask is not null)
                throw new InvalidOperationException("The background worker has already started.");

            _runTask = Task.Run(() => ExecuteAsync(_cancellationTokenSource.Token));
        }

        public Task<string> GetEthicalOpeningQuestionAsync(CancellationToken cancellationToken = default) =>
            _ethicalQuestionCompletion.Task.WaitAsync(cancellationToken);

        public async Task ReindexNowAsync(CancellationToken cancellationToken = default)
        {
            await _reindexLock.WaitAsync(cancellationToken);
            try
            {
                var failures = new List<Exception>();
                try
                {
                    var path = await _projectService.ReadSolutionAsync(cancellationToken);
                    _logger.LogInformation("Project index updated at {Path}.", path);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, "Project indexing failed.");
                    failures.Add(exception);
                }

                try
                {
                    var path = await _projectService.ReadKnowledgebaseAsync(cancellationToken);
                    _logger.LogInformation("Knowledgebase index updated at {Path}.", path);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, "Knowledgebase indexing failed.");
                    failures.Add(exception);
                }

                if (failures.Count > 0)
                    throw new AggregateException("One or more sources could not be indexed.", failures);
            }
            finally
            {
                _reindexLock.Release();
            }
        }

        private async Task<string> GenerateEthicalOpeningQuestionAsync(
            string? previousQuestion,
            CancellationToken cancellationToken)
        {
            var context = await _projectService.GetRelevantContextAsync(
                "security privacy personal data authentication authorization password access control logging encryption consent",
                cancellationToken);
            var prompt = "Je bent een Nederlandse socratische begeleider; je helpt de student zelf ethisch na te denken, je toetst geen feitenkennis. " +
                "Begin bij één concrete, aantoonbare keuze of functie in PROJECTCODE en noem het bestand/onderdeel als dat zichtbaar is. " +
                "Benoem kort welke waarden of belangen kunnen botsen en wie de gevolgen kan ervaren. " +
                "Stel één open, niet-sturende vraag die de student uitnodigt verschillende perspectieven, gevolgen of een lastige afweging te onderzoeken. " +
                "Vraag NIET naar definities, ontbrekende technische kennis of het herkennen van beveiligingsmaatregelen; geef geen quiz, oordeel of oplossing. " +
                "Gebruik KENNISBANK uitsluitend als aanvullende ethische lens, nooit als bewijs over de code; vermeld als er geen relevant fragment is. " +
                "Geef kort dit formaat:\n" +
                "PROJECTKEUZE: <concrete codekeuze en mogelijk ethisch spanningsveld>\n" +
                "SOCRATISCHE VRAAG: <één vraag die eigen afweging stimuleert>\n" +
                "KENNISBANK: <relevant principe of 'Geen relevant fragment gevonden.'>\n" +
                "Verzin geen codefeiten.";
            if (!string.IsNullOrWhiteSpace(previousQuestion))
                prompt += $" Stel niet dezelfde vraag als eerder; kies een andere ethische invalshoek. Eerdere vraag: {previousQuestion}";

            var answer = await _chatService.SendQuestionAsync(
                new Question
                {
                    Id = Guid.NewGuid(),
                    Value = prompt
                },
                context,
                string.Empty,
                cancellationToken);

            _ethicalQuestionCompletion.TrySetResult(answer.Value);
            try
            {
                await _showEthicalQuestionPopupAsync(answer.Value, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Showing the ethical question popup failed.");
            }

            return answer.Value;
        }

        private async Task ExecuteAsync(CancellationToken cancellationToken)
        {
            try
            {
                try
                {
                    await ReindexNowAsync(cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, "Initial project and knowledgebase indexing failed.");
                }

                var previousQuestion = (string?)null;
                var nextIndexAt = GetNextDailyIndexTime(DateTime.Now);
                _logger.LogInformation("Waiting one minute before generating the first ethical question.");
                await Task.Delay(TimeSpan.FromMinutes(1), cancellationToken);
                var nextQuestionAt = DateTime.Now;
                while (!cancellationToken.IsCancellationRequested)
                {
                    var nextRunAt = nextQuestionAt < nextIndexAt ? nextQuestionAt : nextIndexAt;
                    var delay = nextRunAt - DateTime.Now;
                    if (delay > TimeSpan.Zero)
                        await Task.Delay(delay, cancellationToken);

                    var now = DateTime.Now;
                    if (now >= nextIndexAt)
                    {
                        try
                        {
                            await ReindexNowAsync(cancellationToken);
                        }
                        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                        {
                            break;
                        }
                        catch (Exception exception)
                        {
                            _logger.LogError(exception, "Scheduled project and knowledgebase indexing failed.");
                        }

                        nextIndexAt = GetNextDailyIndexTime(DateTime.Now);
                    }

                    if (now >= nextQuestionAt)
                    {
                        try
                        {
                            previousQuestion = await GenerateEthicalOpeningQuestionAsync(
                                previousQuestion,
                                cancellationToken);
                        }
                        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                        {
                            break;
                        }
                        catch (Exception exception)
                        {
                            _logger.LogError(exception, "Generating the ethical question failed.");
                            _ethicalQuestionCompletion.TrySetException(exception);
                        }

                        nextQuestionAt = DateTime.Now.AddMinutes(30);
                    }
                }
            }
            finally
            {
                if (!_ethicalQuestionCompletion.Task.IsCompleted)
                    _ethicalQuestionCompletion.TrySetCanceled(_cancellationTokenSource.Token);

                await _reindexLock.WaitAsync();
                try
                {
                    await _dbContext.DisposeAsync();
                }
                finally
                {
                    _reindexLock.Release();
                    _cancellationTokenSource.Dispose();
                }
            }
        }

        private static DateTime GetNextDailyIndexTime(DateTime now)
        {
            var nextIndex = now.Date.AddHours(2);
            return nextIndex > now ? nextIndex : nextIndex.AddDays(1);
        }

        public void Dispose()
        {
            if (_runTask is null)
            {
                _dbContext.Dispose();
                _reindexLock.Dispose();
                _cancellationTokenSource.Dispose();
                return;
            }

            _cancellationTokenSource.Cancel();
        }
    }
}
