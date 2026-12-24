using BasePoint.Core.Exceptions;
using BasePoint.Core.Extensions;
using BasePoint.Core.Logging;
using BasePoint.Core.Shared;
using Microsoft.Extensions.Logging;

namespace BasePoint.Core.Application.UseCases
{
    public abstract class BaseUseCase<Input, Output>
    {
        public BaseUseCase()
        {
        }

        public UseCaseOutput<Output> CreateSuccessOutput(Output output)
        {
            return new UseCaseOutput<Output>(output);
        }

        public UseCaseOutput<Output> CreateOutputWithErrors(IList<ErrorMessage> errors)
        {
            return new UseCaseOutput<Output>(errors);
        }

        public abstract Task<UseCaseOutput<Output>> InternalExecuteAsync(Input input);

        // The code comes in ErrorCode or else in the message ("code;message"). FluentValidation fills ErrorCode
        // with the name of the validator (NotEmptyValidator) when none is given, which is not a code.
        private static ErrorMessage ToErrorMessage(FluentValidation.Results.ValidationFailure failure)
        {
            var hasOwnCode = !string.IsNullOrEmpty(failure.ErrorCode)
                && !failure.ErrorCode.EndsWith("Validator", StringComparison.Ordinal);

            return hasOwnCode
                ? new ErrorMessage(failure.ErrorCode, failure.ErrorMessage)
                : new ErrorMessage(failure.ErrorMessage);
        }

        public virtual async Task<UseCaseOutput<Output>> ExecuteAsync(Input input)
        {
            UseCaseOutput<Output> output;
            try
            {
                output = await InternalExecuteAsync(input);
            }
            catch (ValidationException ex)
            {
                output = CreateOutputWithErrors(ex.Errors);
            }
            catch (FluentValidation.ValidationException ex)
            {
                if (ex.Errors.Any())
                    output = CreateOutputWithErrors(ex.Errors.SafeSelect(ToErrorMessage).ToList());
                else
                    output = CreateOutputWithErrors([new(ex.Message)]);
            }
            catch (BaseException ex)
            {
                if (ex.InnerException is not null)
                    BasePointLog.CreateLogger(GetType()).LogError(ex, "Error while executing the use case.");

                output = CreateOutputWithErrors(ex.Errors);
            }
            catch (Exception ex)
            {
                BasePointLog.CreateLogger(GetType()).LogError(ex, "Unexpected error while executing the use case.");

                output = CreateOutputWithErrors([new(Constants.ErrorMessages.DefaultErrorMessage)]);
            }

            return output;
        }
    }
}