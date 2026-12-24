using BasePoint.Core.Application.UseCases;
using BasePoint.Core.Exceptions;
using BasePoint.Core.Shared;
using BasePoint.Core.UnitOfWork;
using BasePoint.Core.Domain.Cqrs;
using FluentAssertions;
using Moq;
using Xunit;

namespace BasePoint.Core.Tests.Application.UseCases
{
    public class UnexpectedErrorTests
    {
        private const string Secret = "secret detail";

        private class ThrowingUseCase : BaseUseCase<Exception, bool>
        {
            public override Task<UseCaseOutput<bool>> InternalExecuteAsync(Exception input) => throw input;
        }

        private class UnitOfWork : BaseUnitOfWork
        {
            public override void Dispose() => GC.SuppressFinalize(this);
        }

        [Theory]
        [InlineData(Secret)]
        [InlineData("first; " + Secret)]
        [InlineData("")]
        public async Task ExecuteAsync_UnknownException_ReturnsGenericError(string exceptionMessage)
        {
            var output = await new ThrowingUseCase().ExecuteAsync(new InvalidOperationException(exceptionMessage));

            output.Errors.Should().ContainSingle()
                .Which.ToString().Should().Be(Constants.ErrorMessages.DefaultErrorMessage);
        }

        [Fact]
        public async Task SaveChangesAsync_UnknownException_ReturnsGenericMessage()
        {
            var result = await SaveWith(new InvalidOperationException(Secret));

            result.Success.Should().BeFalse();
            result.Message.Should().Be(Constants.ErrorMessages.DefaultErrorMessage);
        }

        [Fact]
        public async Task SaveChangesAsync_FrameworkException_KeepsItsError()
        {
            var exception = new CommandExecutionException(
                Constants.ErrorMessages.DataIntegrityViolation, new InvalidOperationException(Secret));

            var result = await SaveWith(exception);

            result.Message.Should().Be(Constants.ErrorMessages.DataIntegrityViolation);
        }

        private static async Task<UnitOfWorkResult> SaveWith(Exception exception)
        {
            var command = new Mock<IEntityCommand>();
            command.Setup(x => x.ExecuteAsync()).ThrowsAsync(exception);

            var unitOfWork = new UnitOfWork();
            unitOfWork.AddComand(command.Object);

            return await unitOfWork.SaveChangesAsync();
        }
    }
}
