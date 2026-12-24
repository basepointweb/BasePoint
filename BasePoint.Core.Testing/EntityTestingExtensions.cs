using BasePoint.Core.Domain.Entities.Interfaces;

namespace BasePoint.Core.Testing
{
    public static class EntityTestingExtensions
    {
        /// <summary>The entity as if it had been read from the database: unchanged, with its values kept.</summary>
        public static T AsLoaded<T>(this T entity) where T : IBaseEntity
        {
            entity.SetStateAsUnchanged();

            return entity;
        }
    }
}
