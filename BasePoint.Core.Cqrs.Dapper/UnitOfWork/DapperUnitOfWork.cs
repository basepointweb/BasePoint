using BasePoint.Core.Cqrs.Dapper.EntityCommands;
using BasePoint.Core.Logging;
using BasePoint.Core.UnitOfWork;
using Microsoft.Extensions.Logging;
using System.Data;

namespace BasePoint.Core.Cqrs.Dapper.UnitOfWork
{
    /// <summary>
    /// Runs all the queued commands in one transaction of the connection: either all of them are saved or none.
    /// </summary>
    public class DapperUnitOfWork : BaseUnitOfWork
    {
        private readonly IDbConnection _connection;
        private IDbTransaction _transaction;

        public DapperUnitOfWork(IDbConnection connection) : base()
        {
            _connection = connection;
        }

        public override void Dispose()
        {
            EndTransaction(commit: false);
            GC.SuppressFinalize(this);
        }

        public override async Task<bool> BeforeSaveAsync()
        {
            if (_connection.State != ConnectionState.Open)
                _connection.Open();

            _transaction ??= _connection.BeginTransaction();

            foreach (var command in Commands.OfType<ITransactionalCommand>())
                command.Transaction = _transaction;

            return await base.BeforeSaveAsync();
        }

        public override async Task<UnitOfWorkResult> SaveChangesAsync()
        {
            try
            {
                return await base.SaveChangesAsync();
            }
            finally
            {
                // Still open only when something failed, since a successful save is committed in AfterSave.
                EndTransaction(commit: false);
            }
        }

        public override async Task<bool> AfterSave(bool sucess)
        {
            await base.AfterSave(sucess);

            try
            {
                EndTransaction(commit: sucess);
            }
            catch (Exception ex)
            {
                BasePointLog.CreateLogger(GetType()).LogError(ex, "Error while committing the transaction.");

                return false;
            }

            return sucess;
        }

        public override async Task AfterRollBackAsync()
        {
            EndTransaction(commit: false);

            await base.AfterRollBackAsync();
        }

        private void EndTransaction(bool commit)
        {
            if (_transaction is null)
                return;

            var transaction = _transaction;
            _transaction = null;

            using (transaction)
            {
                if (commit)
                    transaction.Commit();
                else
                    transaction.Rollback();
            }
        }
    }
}
