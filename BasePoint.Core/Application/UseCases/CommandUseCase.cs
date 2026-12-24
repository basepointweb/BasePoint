using BasePoint.Core.Domain.Entities.Interfaces;
using BasePoint.Core.Exceptions;
using BasePoint.Core.Shared;
using BasePoint.Core.UnitOfWork.Interfaces;

namespace BasePoint.Core.Application.UseCases
{
    public abstract class CommandUseCase<Input, Output>(IUnitOfWork unitOfWork) : BaseUseCase<Input, Output>
    {
        public delegate Task<Entity> QueryMethod<InType, Entity>(InType inputValue);
        protected IUnitOfWork UnitOfWork { get; } = unitOfWork;

        /// <summary>
        /// What the caller is told when saving fails without a more specific error. It may be "code;message".
        /// </summary>
        protected virtual string SaveChangesErrorMessage => Constants.ErrorMessages.SaveChangesFailed;

        protected static async Task ThrowsIfEntityAlreadyExistsAsync<InType, Entity, ExistsExceptionType>(
            QueryMethod<InType, Entity> queryMethod, InType inputValue, string errorMessage)
            where Entity : IBaseEntity
            where ExistsExceptionType : BaseException
        {
            Entity entity = await queryMethod.Invoke(inputValue);

            if (entity is not null)
                throw (ExistsExceptionType)Activator.CreateInstance(typeof(ExistsExceptionType), [errorMessage]);
        }

        [Obsolete("It blocks on the task. Use GetByIdOrThrowAsync of the repository.")]
        protected static void ThrowsIfEntityDoesNotExists<InType, Entity, ExistsExceptionType>(
            QueryMethod<InType, Entity> queryMethod, InType inputValue, string errorMessage, out Entity entity)
            where Entity : IBaseEntity
            where ExistsExceptionType : BaseException
        {
            entity = (queryMethod.Invoke(inputValue)).Result;

            if (entity is null)
                throw (ExistsExceptionType)Activator.CreateInstance(typeof(ExistsExceptionType), [errorMessage]);
        }

        [Obsolete("It blocks on the task. Use GetByIdOrThrowAsync of the repository.")]
        protected static void ThrowsResourceNotFoundIfEntityDoesNotExists<InType, Entity>(
            QueryMethod<InType, Entity> queryMethod, InType inValue, string errorMessage, out Entity entity)
            where Entity : IBaseEntity
        {
            ThrowsIfEntityDoesNotExists<InType, Entity, ResourceNotFoundException>(queryMethod, inValue, errorMessage, out entity);
        }

        protected static async Task ThrowsInvalidInputIfEntityExistsAsync<InType, Entity>(
            QueryMethod<InType, Entity> queryMethod, InType inputValue, string errorMessage)
            where Entity : IBaseEntity
        {
            await ThrowsIfEntityAlreadyExistsAsync<InType, Entity, InvalidInputException>(queryMethod, inputValue, errorMessage);
        }

        protected virtual async Task SaveChangesAsync()
        {
            var result = await UnitOfWork.SaveChangesAsync();

            if (!result.Success)
            {
                await UnitOfWork.RollbackAsync();

                // A coded error, such as a data integrity violation, says more than the message of the use case.
                var isSpecific = ErrorMessage.GetErrorCodeFromMessage(result.Message) != Constants.ErrorCodes.DefaultErrorCode;

                throw new ExecutionErrorException(isSpecific ? result.Message : SaveChangesErrorMessage);
            }
        }
    }
}
