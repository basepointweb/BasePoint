using BasePoint.Core.Domain.Cqrs;
using BasePoint.Core.UnitOfWork;
using FluentAssertions;
using Moq;
using Xunit;

namespace BasePoint.Core.Tests.UnitOfWork
{
    public class UnitOfWorkActionsTests
    {
        private class TestUnitOfWork : BaseUnitOfWork
        {
            public List<string> Calls { get; } = [];

            public override Task AfterRollBackAsync() { Calls.Add("rolled back"); return Task.CompletedTask; }

            public override void Dispose() { }
        }

        private static TestUnitOfWork Create(bool commandSucceeds)
        {
            var command = new Mock<IEntityCommand>();
            command.Setup(x => x.ExecuteAsync()).ReturnsAsync(commandSucceeds);
            command.Setup(x => x.AffectedEntity).Returns(Mock.Of<BasePoint.Core.Domain.Entities.Interfaces.IBaseEntity>());

            var unitOfWork = new TestUnitOfWork();
            unitOfWork.AddComand(command.Object);
            unitOfWork.AfterCommit(() => { unitOfWork.Calls.Add("commit"); return Task.CompletedTask; });
            unitOfWork.AfterRollback(() => { unitOfWork.Calls.Add("rollback"); return Task.CompletedTask; });

            return unitOfWork;
        }

        [Theory]
        [InlineData(true, new[] { "commit" })]
        [InlineData(false, new[] { "rolled back", "rollback" })]
        public async Task SaveChanges_RunsTheActionsOfTheResultOnlyOnce(bool succeeds, string[] expected)
        {
            var unitOfWork = Create(succeeds);

            await unitOfWork.SaveChangesAsync();
            await unitOfWork.RollbackAsync();

            unitOfWork.Calls.Should().Equal(expected);
        }

        [Fact]
        public async Task Rollback_WithoutSaving_RunsOnlyTheRollbackActions()
        {
            var unitOfWork = Create(true);

            await unitOfWork.RollbackAsync();

            unitOfWork.Calls.Should().Equal("rolled back", "rollback");
        }

        [Fact]
        public async Task SaveChanges_ActionThrows_KeepsTheSuccessAndRunsTheOthers()
        {
            var unitOfWork = new TestUnitOfWork();
            unitOfWork.AfterCommit(() => throw new InvalidOperationException());
            unitOfWork.AfterCommit(() => { unitOfWork.Calls.Add("second"); return Task.CompletedTask; });

            var result = await unitOfWork.SaveChangesAsync();

            result.Success.Should().BeTrue();
            unitOfWork.Calls.Should().Equal("second");
        }
    }
}
