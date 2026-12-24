using BasePoint.Core.Domain.Entities.Interfaces;
using BasePoint.Core.Exceptions;
using BasePoint.Core.Extensions;

namespace BasePoint.Core.Domain.Repositories.Interfaces
{
    public static class RepositoryExtensions
    {
        /// <summary>
        /// The entity of the id, or <see cref="ResourceNotFoundException"/>. "{0}" in the message receives the id.
        /// It is an extension, not a member of the interface, so a mock of GetById keeps working.
        /// </summary>
        public static async Task<TEntity> GetByIdOrThrowAsync<TEntity>(this IRepository<TEntity> repository, Guid id, string errorMessage)
            where TEntity : IBaseEntity
        {
            var entity = await repository.GetById(id);

            if (entity is null)
                throw new ResourceNotFoundException(errorMessage.Format(id));

            return entity;
        }
    }
}
