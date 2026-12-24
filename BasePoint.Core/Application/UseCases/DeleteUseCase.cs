using BasePoint.Core.Domain.Entities.Interfaces;
using BasePoint.Core.Domain.Repositories.Interfaces;
using BasePoint.Core.Exceptions;
using BasePoint.Core.Extensions;
using BasePoint.Core.UnitOfWork.Interfaces;

namespace BasePoint.Core.Application.UseCases
{
    /// <summary>Deletes an entity. The commands run in this order: dependents, entity, what it referenced.</summary>
    public abstract class DeleteUseCase<TInput, TEntity>(IRepository<TEntity> repository, IUnitOfWork unitOfWork)
        : CommandUseCase<TInput, bool>(unitOfWork)
        where TEntity : IBaseEntity
    {
        protected IRepository<TEntity> Repository { get; } = repository;

        /// <summary>"code;message". "{0}" receives the id.</summary>
        protected abstract string NotFoundMessage { get; }

        protected abstract Guid GetEntityId(TInput input);

        protected virtual Task ValidateAsync(TInput input) => Task.CompletedTask;

        /// <summary>When false, the answer is the same as for an entity that does not exist.</summary>
        protected virtual Task<bool> CanAccessAsync(TEntity entity, TInput input) => Task.FromResult(true);

        /// <summary>Throws when the entity cannot be deleted.</summary>
        protected virtual Task EnsureCanBeDeletedAsync(TEntity entity, TInput input) => Task.CompletedTask;

        protected virtual void Delete(TEntity entity, TInput input) => entity.SetStateAsDeleted();

        /// <summary>Deletes what depends on the entity: it is queued before the entity.</summary>
        protected virtual Task OnDeletingAsync(TEntity entity, TInput input) => Task.CompletedTask;

        /// <summary>Deletes what the entity referenced: it is queued after the entity.</summary>
        protected virtual Task OnDeletingReferencesAsync(TEntity entity, TInput input) => Task.CompletedTask;

        protected virtual Task AfterSavedAsync(TEntity entity, TInput input) => Task.CompletedTask;

        public override async Task<UseCaseOutput<bool>> InternalExecuteAsync(TInput input)
        {
            await ValidateAsync(input);

            var id = GetEntityId(input);
            var entity = await Repository.GetById(id);

            if (entity is null || !await CanAccessAsync(entity, input))
                throw new ResourceNotFoundException(NotFoundMessage.Format(id));

            await EnsureCanBeDeletedAsync(entity, input);

            Delete(entity, input);
            await OnDeletingAsync(entity, input);
            Repository.Persist(entity, UnitOfWork);
            await OnDeletingReferencesAsync(entity, input);

            await SaveChangesAsync();
            await AfterSavedAsync(entity, input);

            return CreateSuccessOutput(true);
        }
    }

    /// <summary><see cref="DeleteUseCase{TInput, TEntity}"/> whose input is the id.</summary>
    public abstract class DeleteUseCase<TEntity>(IRepository<TEntity> repository, IUnitOfWork unitOfWork)
        : DeleteUseCase<Guid, TEntity>(repository, unitOfWork)
        where TEntity : IBaseEntity
    {
        protected override Guid GetEntityId(Guid input) => input;
    }
}
