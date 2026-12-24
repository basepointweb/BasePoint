using BasePoint.Core.Application.Dtos.Output;
using BasePoint.Core.Domain.Entities.Interfaces;
using BasePoint.Core.Domain.Repositories.Interfaces;
using BasePoint.Core.Exceptions;
using BasePoint.Core.Extensions;
using BasePoint.Core.Shared;
using BasePoint.Core.UnitOfWork.Interfaces;

namespace BasePoint.Core.Application.UseCases
{
    /// <summary>
    /// Applies an action to each distinct id and saves once what succeeded. An item that fails does not stop
    /// the others and is reported in the output.
    /// </summary>
    public abstract class BatchUseCase<TInput, TEntity, TOutput>(IRepository<TEntity> repository, IUnitOfWork unitOfWork)
        : CommandUseCase<TInput, TOutput>(unitOfWork)
        where TEntity : IBaseEntity
    {
        protected IRepository<TEntity> Repository { get; } = repository;

        /// <summary>"code;message". "{0}" receives the id.</summary>
        protected abstract string NotFoundMessage { get; }

        protected abstract IEnumerable<Guid> GetIds(TInput input);

        protected virtual Task ValidateAsync(TInput input) => Task.CompletedTask;

        /// <summary>When false, the item is reported as one that does not exist.</summary>
        protected virtual Task<bool> CanAccessAsync(TEntity entity, TInput input) => Task.FromResult(true);

        /// <summary>
        /// Changes one entity, and returns what has to run after the changes are saved, or null. It must not
        /// queue commands before the point where it can fail, since the queue is saved with the other items.
        /// </summary>
        protected abstract Task<Func<Task>> ApplyAsync(TEntity entity, TInput input);

        protected virtual void Persist(TEntity entity, TInput input) => Repository.Persist(entity, UnitOfWork);

        /// <summary>How a failed item is named to the caller.</summary>
        protected virtual string GetLabel(TEntity entity) => entity.Id.ToString();

        /// <summary>Whether the exception fails only the item. Any other one stops the batch, and nothing is saved.</summary>
        protected virtual bool IsItemFailure(Exception exception) => exception is ValidationException;

        protected abstract TOutput ToOutput(int succeeded, IList<BatchFailureOutput> failures);

        public override async Task<UseCaseOutput<TOutput>> InternalExecuteAsync(TInput input)
        {
            await ValidateAsync(input);

            var succeeded = 0;
            var failures = new List<BatchFailureOutput>();
            var afterSaved = new List<Func<Task>>();

            foreach (var (id, entity) in await Repository.FetchByIds(GetIds(input)))
            {
                if (entity is null || !await CanAccessAsync(entity, input))
                {
                    failures.Add(new BatchFailureOutput
                    {
                        Id = id,
                        Label = id.ToString(),
                        Message = new ErrorMessage(NotFoundMessage.Format(id)).Message
                    });
                    continue;
                }

                try
                {
                    var action = await ApplyAsync(entity, input);

                    Persist(entity, input);

                    if (action is not null)
                        afterSaved.Add(action);

                    succeeded++;
                }
                catch (BaseException exception) when (IsItemFailure(exception))
                {
                    failures.Add(new BatchFailureOutput
                    {
                        Id = id,
                        Label = GetLabel(entity),
                        Message = string.Join(" ", exception.Errors.Select(error => error.Message))
                    });
                }
            }

            if (succeeded > 0)
            {
                await SaveChangesAsync();

                foreach (var action in afterSaved)
                    await action();
            }

            return CreateSuccessOutput(ToOutput(succeeded, failures));
        }
    }

    /// <summary><see cref="BatchUseCase{TInput, TEntity, TOutput}"/> that answers <see cref="BatchResultOutput"/>.</summary>
    public abstract class BatchUseCase<TInput, TEntity>(IRepository<TEntity> repository, IUnitOfWork unitOfWork)
        : BatchUseCase<TInput, TEntity, BatchResultOutput>(repository, unitOfWork)
        where TEntity : IBaseEntity
    {
        protected override BatchResultOutput ToOutput(int succeeded, IList<BatchFailureOutput> failures)
        {
            return new BatchResultOutput { Succeeded = succeeded, Failures = failures };
        }
    }
}
