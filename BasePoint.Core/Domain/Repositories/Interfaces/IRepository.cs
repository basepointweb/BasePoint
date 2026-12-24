using BasePoint.Core.Domain.Entities.Interfaces;
using BasePoint.Core.UnitOfWork.Interfaces;

namespace BasePoint.Core.Domain.Repositories.Interfaces
{
    public interface IRepository<Entity> where Entity : IBaseEntity
    {
        void Persist(Entity entity, IUnitOfWork unitOfWork);
        Task<Entity> GetById(Guid id);

        /// <summary>Whether an entity, other than <paramref name="exceptId"/>, has the value in the property.</summary>
        Task<bool> ExistsAsync(string propertyName, object value, Guid? exceptId = null);

        Task<IEnumerable<(Guid Id, Entity Entity)>> FetchByIds(IEnumerable<Guid> ids);
    }
}
