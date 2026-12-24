using BasePoint.Core.Domain.Entities.Interfaces;
using BasePoint.Core.Domain.Repositories.Interfaces;
using BasePoint.Core.Exceptions;
using BasePoint.Core.Extensions;
using BasePoint.Core.UnitOfWork.Interfaces;

namespace BasePoint.Core.Application.UseCases
{
    /// <summary>Loads an entity, changes it, saves and answers.</summary>
    public abstract class EntityActionUseCase<TInput, TEntity, TOutput>(IRepository<TEntity> repository, IUnitOfWork unitOfWork)
        : CommandUseCase<TInput, TOutput>(unitOfWork)
        where TEntity : IBaseEntity
    {
        protected IRepository<TEntity> Repository { get; } = repository;

        /// <summary>"code;message". "{0}" receives the id.</summary>
        protected abstract string NotFoundMessage { get; }

        protected abstract Guid GetEntityId(TInput input);

        protected virtual Task ValidateAsync(TInput input) => Task.CompletedTask;

        protected virtual Task<TEntity> LoadAsync(TInput input) => Repository.GetById(GetEntityId(input));

        /// <summary>When false, the answer is the same as for an entity that does not exist.</summary>
        protected virtual Task<bool> CanAccessAsync(TEntity entity, TInput input) => Task.FromResult(true);

        /// <summary>Changes the entity. When false, nothing changed: nothing is saved and no "after" method runs.</summary>
        protected abstract Task<bool> ApplyAsync(TEntity entity, TInput input);

        protected virtual void Persist(TEntity entity, TInput input) => Repository.Persist(entity, UnitOfWork);

        protected abstract Task<TOutput> ToOutputAsync(TEntity entity, TInput input);

        protected virtual Task AfterSavedAsync(TEntity entity, TInput input) => Task.CompletedTask;

        protected virtual Task AfterSaveFailedAsync(TEntity entity, TInput input) => Task.CompletedTask;

        public override async Task<UseCaseOutput<TOutput>> InternalExecuteAsync(TInput input)
        {
            await ValidateAsync(input);

            var entity = await LoadAsync(input);

            if (entity is null || !await CanAccessAsync(entity, input))
                throw new ResourceNotFoundException(NotFoundMessage.Format(GetEntityId(input)));

            if (await ApplyAsync(entity, input))
            {
                Persist(entity, input);

                try
                {
                    await SaveChangesAsync();
                }
                catch
                {
                    await AfterSaveFailedAsync(entity, input);
                    throw;
                }

                await AfterSavedAsync(entity, input);
            }

            return CreateSuccessOutput(await ToOutputAsync(entity, input));
        }
    }
}
