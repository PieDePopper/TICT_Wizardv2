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

            _runTask = ExecuteAsync(_cancellationTokenSource.Token);
        }

        private async Task ExecuteAsync(CancellationToken cancellationToken)
        {
            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    try
                    {
                        var path = await _projectService.ReadKnowledgebaseAsync(cancellationToken);
                        _logger.LogInformation("Knowledgebase updated at {Path}.", path);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception exception)
                    {
                        _logger.LogError(exception, "The scheduled knowledgebase update failed.");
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
                await _dbContext.DisposeAsync();
            }
        }

        public void Dispose()
        {
            if (_runTask is null)
            {
                _dbContext.Dispose();
                _cancellationTokenSource.Dispose();
                return;
            }

            _cancellationTokenSource.Cancel();
        }
    }
}
