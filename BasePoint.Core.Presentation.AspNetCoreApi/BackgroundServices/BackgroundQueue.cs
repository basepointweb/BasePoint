using System.Threading.Channels;

namespace BasePoint.Core.Presentation.AspNetCoreApi.BackgroundServices
{
    /// <summary>
    /// Runs work after the answer, one item at a time, each in its own scope. A failure is logged and never
    /// stops the API. What is waiting is lost on a restart.
    /// </summary>
    public abstract class BackgroundQueue<T> : BackgroundService
    {
        private readonly Channel<T> _items;
        private readonly IServiceScopeFactory _scopeFactory;

        protected ILogger Logger { get; }

        /// <param name="capacity">Maximum of items waiting; null for no limit.</param>
        protected BackgroundQueue(IServiceScopeFactory scopeFactory, ILogger logger, int? capacity = null)
        {
            _scopeFactory = scopeFactory;
            Logger = logger;
            _items = capacity.HasValue
                ? Channel.CreateBounded<T>(capacity.Value)
                : Channel.CreateUnbounded<T>();
        }

        /// <summary>False when the queue is full, and the item is discarded.</summary>
        public virtual bool Add(T item)
        {
            return _items.Writer.TryWrite(item);
        }

        protected abstract Task ProcessAsync(T item, IServiceProvider services, CancellationToken cancellationToken);

        /// <summary>When true, a failed item stays first in the queue and is tried again after <see cref="RetryDelay"/>.</summary>
        protected virtual bool RetryOnFailure => false;

        protected virtual TimeSpan RetryDelay => TimeSpan.FromMinutes(1);

        /// <summary>When true, what is waiting is processed while the application stops.</summary>
        protected virtual bool ProcessPendingOnStop => false;

        /// <summary>How often <see cref="ProcessIdleAsync"/> runs without new items. Null to wait only for items.</summary>
        protected virtual TimeSpan? IdleInterval => null;

        /// <summary>Runs at the start and every time the queue gets empty.</summary>
        protected virtual Task ProcessIdleAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        protected async Task InScopeAsync(Func<IServiceProvider, Task> action)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();

            await action(scope.ServiceProvider);
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // The start of the application does not wait for the first items.
            await Task.Yield();

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ProcessWaitingAsync(stoppingToken);
                    await ProcessIdleAsync(stoppingToken);
                    await WaitForWorkAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception)
                {
                    Logger.LogError(exception, "The queue {Queue} failed.", GetType().Name);

                    // Returns without throwing when the application stops.
                    await Task.WhenAny(Task.Delay(RetryDelay, stoppingToken));
                }
            }

            await ProcessPendingAsync();
        }

        public override async Task StopAsync(CancellationToken cancellationToken)
        {
            await base.StopAsync(cancellationToken);

            // Since .NET 10 a stop right after the start cancels ExecuteAsync before it runs.
            if (ExecuteTask is { IsCanceled: true })
                await ProcessPendingAsync();
        }

        private async Task ProcessPendingAsync()
        {
            if (!ProcessPendingOnStop)
                return;

            try
            {
                await ProcessWaitingAsync(CancellationToken.None);
            }
            catch (Exception exception)
            {
                Logger.LogError(exception, "The queue {Queue} stopped with items waiting.", GetType().Name);
            }
        }

        private async Task ProcessWaitingAsync(CancellationToken cancellationToken)
        {
            // An item leaves the queue only after being processed.
            while (!cancellationToken.IsCancellationRequested && _items.Reader.TryPeek(out var item))
            {
                try
                {
                    await InScopeAsync(services => ProcessAsync(item, services, cancellationToken));
                }
                catch (Exception exception) when (!RetryOnFailure && !cancellationToken.IsCancellationRequested)
                {
                    Logger.LogError(exception, "An item of the queue {Queue} was not processed.", GetType().Name);
                }

                _items.Reader.TryRead(out _);
            }
        }

        private async Task WaitForWorkAsync(CancellationToken stoppingToken)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);

            if (IdleInterval is TimeSpan interval)
                timeout.CancelAfter(interval);

            try
            {
                await _items.Reader.WaitToReadAsync(timeout.Token);
            }
            catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
            {
            }
        }
    }
}
