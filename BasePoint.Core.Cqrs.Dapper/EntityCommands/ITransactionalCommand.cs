using System.Data;

namespace BasePoint.Core.Cqrs.Dapper.EntityCommands
{
    /// <summary>
    /// A command that runs inside the transaction of the unit of work.
    /// </summary>
    public interface ITransactionalCommand
    {
        IDbTransaction Transaction { get; set; }
    }
}
