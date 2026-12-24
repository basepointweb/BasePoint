using BasePoint.Core.Domain.Entities;
using BasePoint.Core.Domain.Repositories.Interfaces;
using BasePoint.Core.UnitOfWork.Interfaces;

namespace BasePoint.Core.Application.UseCases
{
    /// <summary>Loads an entity by id and inactivates it. Saves only when the state changes.</summary>
    public abstract class InactivateUseCase<TEntity, TOutput>(IRepository<TEntity> repository, IUnitOfWork unitOfWork)
        : EntityActionUseCase<Guid, TEntity, TOutput>(repository, unitOfWork)
        where TEntity : ActivatableEntity
    {
        protected override Guid GetEntityId(Guid input) => input;

        protected override Task<bool> ApplyAsync(TEntity entity, Guid input)
        {
            var wasActive = entity.IsActive;

            entity.Inactivate();

            return Task.FromResult(entity.IsActive != wasActive);
        }
    }
}
