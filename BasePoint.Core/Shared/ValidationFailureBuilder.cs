using FluentValidation.Results;

namespace BasePoint.Core.Shared
{
    public class ValidationFailureBuilder
    {
        public static ValidationFailure Build(string validationMessage)
        {
            return ConvertMessageToErrorMessage(validationMessage);
        }

        private static ValidationFailure ConvertMessageToErrorMessage(string message)
        {
            var errorMessage = ErrorMessage.ConvertMessageToErrorMessage(message);

            return new ValidationFailure()
            {
                ErrorCode = errorMessage.Code,
                ErrorMessage = errorMessage.Message
            };
        }
    }
}
