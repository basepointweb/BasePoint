using BasePoint.Core.Domain.Cqrs;

namespace BasePoint.Core.UnitOfWork.Interfaces
{
    public interface IUnitOfWork : IDisposable
    {
        void AddComand(IEntityCommand command);

        Task<UnitOfWorkResult> SaveChangesAsync();

        Task RollbackAsync();

        /// <summary>
        /// Runs after the next successful save, once the changes are committed. A failure of the action is
        /// logged and does not change the result of the save.
        /// </summary>
        void AfterCommit(Func<Task> action);

        /// <summary>Runs when the next save fails or the changes are rolled back.</summary>
        void AfterRollback(Func<Task> action);

        void SetEntitiesPersistedState();
    }
}