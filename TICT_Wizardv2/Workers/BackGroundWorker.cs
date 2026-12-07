using Microsoft.Extensions.Logging;
using TICT_Wizardv2.Data;
using TICT_Wizardv2.Services.ProjectService;

namespace TICT_Wizardv2.Workers
{
    public sealed class BackGroundWorker : IDisposable
    {
        private readonly IProjectService _projectService;
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<BackGroundWorker> _logger;
        private readonly CancellationTokenSource _cancellationTokenSource = new();
        private readonly SemaphoreSlim _reindexLock = new(1, 1);
        private Task? _runTask;

        public BackGroundWorker(
            IProjectService projectService,
            ApplicationDbContext dbContext,
            ILogger<BackGroundWorker> logger)
        {
            _projectService = projectService;
            _dbContext = dbContext;
            _logger = logger;
        }

        public void Start()
        {
            if (_runTask is not null)
                throw new InvalidOperationException("The background worker has already started.");

            _runTask = Task.Run(() => ExecuteAsync(_cancellationTokenSource.Token));
        }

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

        private async Task ExecuteAsync(CancellationToken cancellationToken)
        {
            try
            {
                while (!cancellationToken.IsCancellationRequested)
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
                        _logger.LogError(exception, "Background project and knowledgebase indexing failed.");
                    }

                    var now = DateTime.Now;
                    var nextRun = now.Date.AddHours(2);
                    if (nextRun <= now)
                        nextRun = nextRun.AddDays(1);

                    try
                    {
                        await Task.Delay(nextRun - now, cancellationToken);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        break;
                    }
                }
            }
            finally
            {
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
