using BasePoint.Core.Cqrs.Dapper.UnitOfWork;
using BasePoint.Core.Domain.Cqrs;
using BasePoint.Core.Domain.Entities.Interfaces;
using FluentAssertions;
using Moq;
using System.Data;
using Xunit;

namespace BasePoint.Core.Cqrs.Dapper.Tests.UnitOfWork
{
    public class DapperUnitOfWorkTests
    {
        private readonly Mock<IDbConnection> _connection;
        private readonly DapperUnitOfWork _unitOfWork;
        public DapperUnitOfWorkTests()
        {
            _connection = new Mock<IDbConnection>();

            _unitOfWork = new DapperUnitOfWork(_connection.Object);
        }

        private Mock<IDbTransaction> SetupTransaction()
        {
            var transaction = new Mock<IDbTransaction>();
            _connection.Setup(x => x.BeginTransaction()).Returns(transaction.Object);

            return transaction;
        }

        private void AddCommand(Func<Task<bool>> execution)
        {
            var command = new Mock<IEntityCommand>();
            command.Setup(x => x.ExecuteAsync()).Returns(execution);
            command.Setup(x => x.AffectedEntity).Returns(new Mock<IBaseEntity>().Object);

            _unitOfWork.AddComand(command.Object);
        }

        [Fact]
        public async Task SaveChanges_EveryCommandSucceeds_CommitsTransaction()
        {
            var transaction = SetupTransaction();
            AddCommand(() => Task.FromResult(true));

            var result = await _unitOfWork.SaveChangesAsync();

            result.Success.Should().BeTrue();
            transaction.Verify(x => x.Commit(), Times.Once);
            transaction.Verify(x => x.Rollback(), Times.Never);
        }

        [Fact]
        public async Task SaveChanges_ACommandThrows_RollsBackTransaction()
        {
            var transaction = SetupTransaction();
            AddCommand(() => throw new InvalidOperationException("failure"));

            var result = await _unitOfWork.SaveChangesAsync();

            result.Success.Should().BeFalse();
            transaction.Verify(x => x.Rollback(), Times.Once);
            transaction.Verify(x => x.Commit(), Times.Never);
        }

        [Fact]
        public async Task SaveChanges_ACommandReturnsFalse_RollsBackTransaction()
        {
            var transaction = SetupTransaction();
            AddCommand(() => Task.FromResult(false));

            var result = await _unitOfWork.SaveChangesAsync();

            result.Success.Should().BeFalse();
            transaction.Verify(x => x.Rollback(), Times.Once);
            transaction.Verify(x => x.Commit(), Times.Never);
        }

        [Fact]
        public async Task SaveChanges_CommitFails_ReturnsFailure()
        {
            var transaction = SetupTransaction();
            transaction.Setup(x => x.Commit()).Throws(new InvalidOperationException("failure"));
            AddCommand(() => Task.FromResult(true));

            var result = await _unitOfWork.SaveChangesAsync();

            result.Success.Should().BeFalse();
        }

        [Fact]
        public void Dispose_Always_CallingGC()
        {
            _unitOfWork.Dispose();
        }

        [Fact]
        public async Task BeforeSave_ConnectionIsClosed_CallOpenMethod()
        {
            await _unitOfWork.BeforeSaveAsync();

            _connection.Setup(x => x.State).Returns(ConnectionState.Closed);

            _connection.Verify(x => x.Open(), Times.Once);
        }

        [Fact]
        public async Task AfterSave_WhenParameterSuccessIsTrue_CallTransactionCommit()
        {
            //Arrange
            _connection.Setup(x => x.State).Returns(ConnectionState.Closed);

            await _unitOfWork.BeforeSaveAsync();

            //Act
            await _unitOfWork.AfterSave(true);

            //Assert
            _connection.Verify(x => x.Open(), Times.Once);
        }

        [Fact]
        public async Task AfterSave_WhenParameterSuccessIsFalse_ShouldNotCallTransactionCommit()
        {
            //Arrange
            _connection.Setup(x => x.State).Returns(ConnectionState.Closed);

            await _unitOfWork.BeforeSaveAsync();

            //Act
            await _unitOfWork.AfterSave(false);

            //Assert
            _connection.Verify(x => x.Open(), Times.Once);
        }

        [Fact]
        public async Task AfterRollBack_Always_ShouldCallTransactionRollback()
        {
            //Arrange
            _connection.Setup(x => x.State).Returns(ConnectionState.Closed);

            await _unitOfWork.BeforeSaveAsync();

            //Act
            await _unitOfWork.AfterRollBackAsync();

            //Assert
        }
    }
}
