using BasePoint.Core.Domain.Cqrs;
using BasePoint.Core.Domain.Cqrs.CommandProviders;
using BasePoint.Core.Domain.Entities.Interfaces;
using BasePoint.Core.Domain.Enumerators;
using BasePoint.Core.Domain.Interceptors;
using BasePoint.Core.Domain.Repositories.Interfaces;
using BasePoint.Core.UnitOfWork.Interfaces;

namespace BasePoint.Core.Domain.Repositories
{
    public abstract class Repository<Entity> : IRepository<Entity> where Entity : IBaseEntity
    {
        private readonly ICqrsCommandProvider<Entity> _commandProvider;

        private readonly Dictionary<EntityState, Func<Entity, IEntityCommand>> _persistenceMethods = [];

        protected Repository(
            ICqrsCommandProvider<Entity> commandProvider)
        {
            _commandProvider = commandProvider;

            _persistenceMethods[EntityState.New] = _commandProvider.GetAddCommand;
            _persistenceMethods[EntityState.Updated] = _commandProvider.GetUpdateCommand;
            _persistenceMethods[EntityState.Deleted] = _commandProvider.GetDeleteCommand;
            _persistenceMethods[EntityState.PersistedDeleted] = _commandProvider.GetDeleteCommand;
        }

        public virtual void Persist(Entity entity, IUnitOfWork unitOfWork)
        {
            var persistenceMethod = _persistenceMethods.GetValueOrDefault(entity.State);

            if (persistenceMethod is not null)
                unitOfWork.AddComand(persistenceMethod(entity));
        }

        public virtual void PersistRange(IEnumerable<Entity> entities, IUnitOfWork unitOfWork)
        {
            foreach (var entity in entities)
                Persist(entity, unitOfWork);
        }

        public virtual async Task<Entity> GetById(Guid id)
        {
            return HandleAfterGetFromCommandProvider(await _commandProvider.GetById(id));
        }

        public virtual Task<bool> ExistsAsync(string propertyName, object value, Guid? exceptId = null)
        {
            return _commandProvider.ExistsAsync(propertyName, value, exceptId);
        }

        public virtual async Task<IEnumerable<(Guid Id, Entity Entity)>> FetchByIds(IEnumerable<Guid> ids)
        {
            var requestedIds = ids.Distinct().ToList();

            if (requestedIds.Count == 0)
                return [];

            var entities = HandleAfterGetListFromCommandProvider(await _commandProvider.GetByIds(requestedIds))
                .ToDictionary(entity => entity.Id);

            return requestedIds.Select(id => (id, entities.GetValueOrDefault(id))).ToList();
        }

        protected virtual T HandleAfterGetFromCommandProvider<T>(T entity) where T : IBaseEntity
        {
            if (entity is null)
                return default;

            entity.SetStateAsUnchanged();

            var interceptor = new EntityStateControlInterceptor(entity);

            return interceptor.CreateEntityWihStateControl(entity);
        }

        protected virtual IList<T> HandleAfterGetListFromCommandProvider<T>(IEnumerable<T> entities) where T : IBaseEntity
        {
            return entities.Select(entity => HandleAfterGetFromCommandProvider(entity)).ToList();
        }
    }
}