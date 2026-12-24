using BasePoint.Core.Domain.Cqrs;
using BasePoint.Core.Exceptions;
using BasePoint.Core.Logging;
using BasePoint.Core.Shared;
using BasePoint.Core.UnitOfWork.Interfaces;
using Microsoft.Extensions.Logging;

namespace BasePoint.Core.UnitOfWork
{
    public abstract class BaseUnitOfWork : IUnitOfWork
    {
        public IList<IEntityCommand> Commands { get; }

        private readonly List<Func<Task>> _afterCommitActions = [];
        private readonly List<Func<Task>> _afterRollbackActions = [];

        public BaseUnitOfWork()
        {
            Commands = [];
        }

        public void AddComand(IEntityCommand command)
        {
            Commands.Add(command);
        }

        public void AfterCommit(Func<Task> action)
        {
            _afterCommitActions.Add(action);
        }

        public void AfterRollback(Func<Task> action)
        {
            _afterRollbackActions.Add(action);
        }

        public void SetEntitiesPersistedState()
        {
            foreach (var command in Commands)
            {
                command.AffectedEntity.SetStateAsPersisted();
            }
        }

        public virtual async Task<bool> BeforeSaveAsync()
        {
            return await Task.FromResult(true);
        }

        public virtual async Task<bool> AfterSave(bool sucess)
        {
            return await Task.FromResult(sucess);
        }

        public virtual async Task AfterRollBackAsync()
        {
            await Task.FromResult(() => { });
        }

        public virtual async Task<UnitOfWorkResult> SaveChangesAsync()
        {
            UnitOfWorkResult result;

            try
            {
                result = await ExecuteCommandsAsync();
            }
            catch
            {
                await RunAfterRollbackActionsAsync();
                throw;
            }

            if (result.Success)
                await RunAfterCommitActionsAsync();
            else
                await RunAfterRollbackActionsAsync();

            return result;
        }

        private async Task<UnitOfWorkResult> ExecuteCommandsAsync()
        {
            bool sucess = await BeforeSaveAsync();
            var result = new UnitOfWorkResult(true, "Execute successfully.");

            if (!sucess)
                return new UnitOfWorkResult(false, "Error while preparing changes to be saved.");

            try
            {
                foreach (var command in Commands)
                {
                    sucess = await command.ExecuteAsync();

                    if (!sucess)
                    {
                        result = new UnitOfWorkResult(false, "Error to saving changes: a command was not executed.");
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                sucess = false;
                BasePointLog.CreateLogger(GetType()).LogError(ex, "Error while saving changes.");

                // The message of a framework exception is meant for the caller; any other one stays in the log.
                result = new UnitOfWorkResult(false, ex is BaseException baseException
                    ? baseException.Errors[Constants.ZeroBasedFirstIndex].ToString()
                    : Constants.ErrorMessages.DefaultErrorMessage);
            }
            finally
            {
                if (sucess)
                {
                    sucess = await AfterSave(sucess);

                    if (!sucess)
                        result = new UnitOfWorkResult(false, "Error while executing post saving.");
                }

                if (sucess)
                    SetEntitiesPersistedState();

                Commands.Clear();
            }

            return result;
        }
        public abstract void Dispose();

        public async Task RollbackAsync()
        {
            Commands.Clear();

            await RunAfterRollbackActionsAsync();
        }

        private Task RunAfterCommitActionsAsync()
        {
            var actions = _afterCommitActions.ToList();

            _afterCommitActions.Clear();
            _afterRollbackActions.Clear();

            return RunActionsAsync(actions);
        }

        private async Task RunAfterRollbackActionsAsync()
        {
            var actions = _afterRollbackActions.ToList();

            _afterCommitActions.Clear();
            _afterRollbackActions.Clear();

            if (actions.Count == 0)
                return;

            // The actions run with the transaction already undone.
            await RunActionsAsync([AfterRollBackAsync, .. actions]);
        }

        private async Task RunActionsAsync(IList<Func<Task>> actions)
        {
            foreach (var action in actions)
            {
                try
                {
                    await action();
                }
                catch (Exception ex)
                {
                    BasePointLog.CreateLogger(GetType()).LogError(ex, "Error while running an action after saving.");
                }
            }
        }
    }
}