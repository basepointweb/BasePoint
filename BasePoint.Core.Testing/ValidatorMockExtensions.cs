using FluentValidation;
using FluentValidation.Results;
using Moq;

namespace BasePoint.Core.Testing
{
    public static class ValidatorMockExtensions
    {
        /// <summary>
        /// Makes ValidateAndThrow and ValidateAndThrowAsync fail with the message, in the "code;text" format.
        /// </summary>
        public static Mock<IValidator<T>> SetupInvalid<T>(this Mock<IValidator<T>> validator, string message)
        {
            var exception = new ValidationException([new ValidationFailure("Input", message)]);

            validator.Setup(x => x.Validate(It.IsAny<ValidationContext<T>>())).Throws(exception);

            validator.Setup(x => x.ValidateAsync(It.IsAny<ValidationContext<T>>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(exception);

            return validator;
        }
    }
}
