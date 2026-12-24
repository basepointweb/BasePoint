using BasePoint.Core.Application.UseCases;
using BasePoint.Core.Shared;
using BasePoint.Core.UnitOfWork;
using BasePoint.Core.UnitOfWork.Interfaces;
using FluentAssertions;
using Moq;
using Xunit;

namespace BasePoint.Core.Tests.Application.UseCases
{
    public class SaveChangesErrorTests
    {
        private const string OwnMessage = "101;The product could not be saved.";

        private class DefaultUseCase(IUnitOfWork unitOfWork) : CommandUseCase<bool, bool>(unitOfWork)
        {
            public override async Task<UseCaseOutput<bool>> InternalExecuteAsync(bool input)
            {
                await SaveChangesAsync();

                return CreateSuccessOutput(true);
            }
        }

        private class OwnMessageUseCase(IUnitOfWork unitOfWork) : DefaultUseCase(unitOfWork)
        {
            protected override string SaveChangesErrorMessage => OwnMessage;
        }

        private static Mock<IUnitOfWork> FailingWith(string message)
        {
            var unitOfWork = new Mock<IUnitOfWork>();
            unitOfWork.Setup(x => x.SaveChangesAsync()).ReturnsAsync(new UnitOfWorkResult(false, message));

            return unitOfWork;
        }

        [Theory]
        [InlineData("000;An unexpected error occurred.")]
        [InlineData("Error to saving changes: a command was not executed.")]
        public async Task ExecuteAsync_SaveFailsWithoutSpecificError_ReturnsUseCaseMessage(string resultMessage)
        {
            var unitOfWork = FailingWith(resultMessage);

            var output = await new OwnMessageUseCase(unitOfWork.Object).ExecuteAsync(true);

            output.Errors.Should().ContainSingle().Which.ToString().Should().Be(OwnMessage);
            unitOfWork.Verify(x => x.RollbackAsync(), Times.Once);
        }

        [Fact]
        public async Task ExecuteAsync_SaveFailsWithSpecificError_KeepsIt()
        {
            var unitOfWork = FailingWith(Constants.ErrorMessages.DataIntegrityViolation);

            var output = await new OwnMessageUseCase(unitOfWork.Object).ExecuteAsync(true);

            output.Errors.Should().ContainSingle()
                .Which.ToString().Should().Be(Constants.ErrorMessages.DataIntegrityViolation);
        }

        [Fact]
        public async Task ExecuteAsync_UseCaseWithoutMessage_ReturnsDefaultMessage()
        {
            var output = await new DefaultUseCase(FailingWith("failure").Object).ExecuteAsync(true);

            output.Errors.Should().ContainSingle()
                .Which.ToString().Should().Be(Constants.ErrorMessages.SaveChangesFailed);
        }
    }
}
