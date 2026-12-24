using BasePoint.Core.Domain.Entities.Interfaces;

namespace BasePoint.Core.Domain.Cqrs.CommandProviders
{
    public interface ICqrsCommandProvider<Entity> where Entity : IBaseEntity
    {
        IEntityCommand GetAddCommand(Entity entity);

        IEntityCommand GetUpdateCommand(Entity entity);

        IEntityCommand GetDeleteCommand(Entity entity);
        Task<Entity> GetById(Guid id);

        /// <summary>The entities with these ids, in a single query. An id without entity is simply not returned.</summary>
        Task<IList<Entity>> GetByIds(IEnumerable<Guid> ids);

        Task<bool> ExistsAsync(string propertyName, object value, Guid? exceptId = null);
    }
}