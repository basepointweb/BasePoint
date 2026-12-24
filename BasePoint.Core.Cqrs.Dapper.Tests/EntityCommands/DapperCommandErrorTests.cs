using BasePoint.Core.Cqrs.Dapper.EntityCommands;
using BasePoint.Core.Domain.Entities.Interfaces;
using BasePoint.Core.Exceptions;
using BasePoint.Core.Shared;
using Dapper;
using FluentAssertions;
using Moq;
using System.Data;
using System.Data.Common;
using Xunit;

namespace BasePoint.Core.Cqrs.Dapper.Tests.EntityCommands
{
    public class DapperCommandErrorTests
    {
        private class SqlStateException(string sqlState) : DbException("secret detail")
        {
            public override string SqlState => sqlState;
        }

        private class FailingCommand(Exception exception)
            : DapperCommand<IBaseEntity>(new Mock<IDbConnection>().Object, new Mock<IBaseEntity>().Object)
        {
            public override IList<CommandDefinition> CreateCommandDefinitions(IBaseEntity entity) => throw exception;
        }

        [Theory]
        [InlineData("23000", "008")]
        [InlineData("23505", "008")]
        [InlineData("42000", "000")]
        [InlineData(null, "000")]
        public async Task ExecuteAsync_DatabaseException_HidesDetailAndKeepsInnerException(string sqlState, string code)
        {
            var original = new SqlStateException(sqlState);

            var action = () => new FailingCommand(original).ExecuteAsync();

            var exception = (await action.Should().ThrowAsync<CommandExecutionException>()).Which;
            exception.InnerException.Should().BeSameAs(original);
            exception.Errors.Should().ContainSingle().Which.Code.Should().Be(code);
            exception.Message.Should().NotContain("secret detail");
        }
    }
}
