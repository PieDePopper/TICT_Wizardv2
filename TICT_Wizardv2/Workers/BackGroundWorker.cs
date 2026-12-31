using Microsoft.Extensions.Logging;
using TICT_Wizardv2.Data;
using TICT_Wizardv2.Models;
using TICT_Wizardv2.Services.ChatService;
using TICT_Wizardv2.Services.ProjectService;

namespace TICT_Wizardv2.Workers
{
    public sealed class BackGroundWorker : IDisposable
    {
        private static readonly (string Theme, string SearchTerms)[] OpeningQuestionFocuses =
        {
            ("privacy and personal data", "privacy personal data consent data collection storage"),
            ("accessibility and inclusion", "accessibility interface usability screen reader language inclusion"),
            ("transparency and user understanding", "transparency notification explanation user information communication"),
            ("user autonomy and control", "user control choice opt out defaults automation recommendations"),
            ("accountability and error handling", "accountability errors logging responsibility monitoring recovery")
        };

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

        public event Action<string>? EthicalOpeningQuestionGenerated;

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
            int questionIndex,
            CancellationToken cancellationToken)
        {
            var focus = OpeningQuestionFocuses[questionIndex % OpeningQuestionFocuses.Length];
            var context = await _projectService.GetRelevantContextAsync(
                focus.SearchTerms,
                cancellationToken,
                includeKnowledgebase: false,
                topN: 2,
                requireOpenSolution: true);
            var answer = await _chatService.GenerateOpeningQuestionAsync(
                context,
                previousQuestion,
                focus.Theme,
                cancellationToken);

            if (!_ethicalQuestionCompletion.TrySetResult(answer.Value))
                EthicalOpeningQuestionGenerated?.Invoke(answer.Value);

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
                var previousQuestion = (string?)null;
                var openingQuestionIndex = 0;
                var hasGeneratedQuestion = false;
                var nextQuestionCheckAt = DateTime.Now;
                var nextIndexAt = GetNextDailyIndexTime(DateTime.Now);

                while (!cancellationToken.IsCancellationRequested)
                {
                    var waitUntil = hasGeneratedQuestion ? nextQuestionCheckAt : DateTime.Now;
                    var remaining = waitUntil - DateTime.Now;
                    if (remaining > TimeSpan.Zero)
                        await Task.Delay(remaining, cancellationToken);

                    var solutionIsOpen = await _projectService.HasOpenSolutionAsync(cancellationToken);
                    if (!solutionIsOpen)
                    {
                        _logger.LogInformation("No solution is open; checking again in 10 seconds.");
                        await Task.Delay(TimeSpan.FromSeconds(10), cancellationToken);
                        continue;
                    }

                    if (!hasGeneratedQuestion || DateTime.Now >= nextIndexAt)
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
                            _logger.LogError(exception, "Project and knowledgebase indexing before reflection question failed.");
                        }

                        nextIndexAt = GetNextDailyIndexTime(DateTime.Now);
                    }

                    try
                    {
                        previousQuestion = await GenerateEthicalOpeningQuestionAsync(
                            previousQuestion,
                            openingQuestionIndex,
                            cancellationToken);
                        openingQuestionIndex++;
                        hasGeneratedQuestion = true;
                        nextQuestionCheckAt = DateTime.Now.AddMinutes(2);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception exception)
                    {
                        _logger.LogError(exception, "Generating the ethical question failed.");
                        _ethicalQuestionCompletion.TrySetException(exception);
                        hasGeneratedQuestion = true;
                        nextQuestionCheckAt = DateTime.Now.AddHours(1);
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
