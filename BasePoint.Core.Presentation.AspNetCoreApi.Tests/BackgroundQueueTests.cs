using BasePoint.Core.Presentation.AspNetCoreApi.BackgroundServices;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System.Collections.Concurrent;
using Xunit;

namespace BasePoint.Core.Presentation.AspNetCoreApi.Tests
{
    public class BackgroundQueueTests
    {
        private class SampleQueue : BackgroundQueue<string>
        {
            private readonly bool _retry;
            private readonly bool _processOnStop;
            private int _failures;

            public ConcurrentQueue<string> Processed { get; } = new();
            public int IdleRuns;

            public SampleQueue(int failures = 0, bool retry = false, bool processOnStop = false, int? capacity = null)
                : base(new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
                    NullLogger.Instance, capacity)
            {
                _failures = failures;
                _retry = retry;
                _processOnStop = processOnStop;
            }

            protected override bool RetryOnFailure => _retry;
            protected override bool ProcessPendingOnStop => _processOnStop;
            protected override TimeSpan RetryDelay => TimeSpan.FromMilliseconds(10);
            protected override TimeSpan? IdleInterval => TimeSpan.FromMilliseconds(10);

            protected override Task ProcessAsync(string item, IServiceProvider services, CancellationToken cancellationToken)
            {
                if (_failures-- > 0)
                    throw new InvalidOperationException("Failure");

                Processed.Enqueue(item);

                return Task.CompletedTask;
            }

            protected override Task ProcessIdleAsync(CancellationToken cancellationToken)
            {
                Interlocked.Increment(ref IdleRuns);

                return Task.CompletedTask;
            }
        }

        private static async Task WaitUntil(Func<bool> condition)
        {
            for (var i = 0; i < 500 && !condition(); i++)
                await Task.Delay(10);

            condition().Should().BeTrue();
        }

        [Theory]
        [InlineData(false, new[] { "B" })]
        [InlineData(true, new[] { "A", "B" })]
        public async Task Execute_ItemFails_DiscardsOrRetriesIt(bool retry, string[] expected)
        {
            var queue = new SampleQueue(failures: 1, retry: retry);
            queue.Add("A");
            queue.Add("B");

            await queue.StartAsync(CancellationToken.None);
            await WaitUntil(() => queue.Processed.Count == expected.Length);
            await queue.StopAsync(CancellationToken.None);

            queue.Processed.Should().Equal(expected);
        }

        [Fact]
        public async Task Execute_NoItems_RunsIdleWorkRepeatedly()
        {
            var queue = new SampleQueue();

            await queue.StartAsync(CancellationToken.None);
            await WaitUntil(() => queue.IdleRuns >= 3);
            await queue.StopAsync(CancellationToken.None);
        }

        [Fact]
        public async Task Stop_ProcessPendingOnStop_ProcessesWhatIsWaiting()
        {
            var queue = new SampleQueue(processOnStop: true);
            await queue.StartAsync(CancellationToken.None);

            queue.Add("A");
            await queue.StopAsync(CancellationToken.None);
            await queue.ExecuteTask;

            queue.Processed.Should().Equal("A");
        }

        [Fact]
        public async Task Execute_BoundedQueue_ProcessesTheItems()
        {
            var queue = new SampleQueue(capacity: 2);
            queue.Add("A");

            await queue.StartAsync(CancellationToken.None);
            await WaitUntil(() => queue.Processed.Count == 1);
            await queue.StopAsync(CancellationToken.None);

            queue.Processed.Should().Equal("A");
        }

        [Fact]
        public void Add_FullQueue_ReturnsFalse()
        {
            var queue = new SampleQueue(capacity: 1);

            queue.Add("A").Should().BeTrue();
            queue.Add("B").Should().BeFalse();
        }
    }
}
