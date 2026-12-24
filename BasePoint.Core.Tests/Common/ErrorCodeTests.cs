using BasePoint.Core.Application.Dtos.Input;
using BasePoint.Core.Application.Dtos.Validators;
using BasePoint.Core.Application.Services;
using BasePoint.Core.Application.UseCases;
using BasePoint.Core.Shared;
using FluentAssertions;
using FluentValidation;
using FluentValidation.Results;
using Xunit;

namespace BasePoint.Core.Tests.Common
{
    public class ErrorCodeTests
    {
        private class ThrowingUseCase : BaseUseCase<ValidationFailure, bool>
        {
            public override Task<UseCaseOutput<bool>> InternalExecuteAsync(ValidationFailure input) =>
                throw new ValidationException([input]);
        }

        [Fact]
        public void ErrorMessage_TextWithSeparator_KeepsTheWholeText()
        {
            var error = new ErrorMessage("101;First; second");

            error.Code.Should().Be("101");
            error.Message.Should().Be("First; second");
            ValidationFailureBuilder.Build("101;First; second").ErrorMessage.Should().Be("First; second");
        }

        [Fact]
        public async Task ExecuteAsync_FailureOfTheBuilder_KeepsCodeAndMessage()
        {
            var output = await new ThrowingUseCase().ExecuteAsync(ValidationFailureBuilder.Build("101;First; second"));

            output.Errors.Should().ContainSingle()
                .Which.Should().BeEquivalentTo(new ErrorMessage("101", "First; second"));
        }

        [Theory]
        [InlineData("101", "Invalid name.", "101", "Invalid name.")]
        [InlineData("NotEmptyValidator", "Invalid name.", "000", "Invalid name.")]
        [InlineData(null, "102;Invalid name.", "102", "Invalid name.")]
        [InlineData("101", "First; second", "101", "First; second")]
        public async Task ExecuteAsync_ValidationFailure_ReturnsItsCode(
            string errorCode, string message, string expectedCode, string expectedMessage)
        {
            var failure = new ValidationFailure("Name", message) { ErrorCode = errorCode };

            var output = await new ThrowingUseCase().ExecuteAsync(failure);

            output.Errors.Should().ContainSingle()
                .Which.Should().BeEquivalentTo(new ErrorMessage(expectedCode, expectedMessage));
        }

        [Theory]
        [InlineData(1, true)]
        [InlineData(500, true)]
        [InlineData(501, false)]
        public void Validate_ItemsPerPage_RespectsTheDefaultMaximum(int itemsPerPage, bool isValid)
        {
            var input = new GetPaginatedResultsInput { PageNumber = 1, ItemsPerPage = itemsPerPage, Filters = [] };

            new GetPaginatedResultsInputValidator().Validate(input).IsValid.Should().Be(isValid);
        }

        [Fact]
        public void Validate_ItemsPerPageAboveGivenMaximum_IsInvalid()
        {
            var input = new GetPaginatedResultsInput { PageNumber = 1, ItemsPerPage = 11, Filters = [] };

            new GetPaginatedResultsInputValidator(10).Validate(input).IsValid.Should().BeFalse();
        }

        [Fact]
        public void GenerateToken_WithoutClaimsAndExpiration_ReturnsToken()
        {
            var token = new TokenAuthentication().GenerateToken(new string('k', 64), expirationInMinutes: null);

            token.Should().NotBeNullOrEmpty();
        }
    }
}
