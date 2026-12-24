using BasePoint.Core.Cqrs.Dapper.EntityCommands;
using BasePoint.Core.Cqrs.Dapper.TableDefinitions;
using BasePoint.Core.Domain.Entities.Interfaces;
using FluentAssertions;
using Moq;
using System.Data;
using Xunit;

namespace BasePoint.Core.Cqrs.Dapper.Tests.EntityCommands
{
    public class DapperCommandUpdateTests
    {
        [Theory]
        [InlineData(null)]
        [InlineData("NotAColumn")]
        public void CreateAnUpdateCommandFromParameters_NoColumnToSave_CreatesNoCommand(string property)
        {
            var command = new DapperCommand<IBaseEntity>(new Mock<IDbConnection>().Object, new Mock<IBaseEntity>().Object);
            var parameters = new Dictionary<string, object>();

            if (property is not null)
                parameters.Add(property, "value");

            var commandDefinition = command.CreateAnUpdateCommandFromParameters(
                parameters,
                new DapperTableDefinition { TableName = "Sample", ColumnDefinitions = [] },
                new Dictionary<string, object> { { "Id", Guid.NewGuid() } });

            commandDefinition.Should().BeNull();
            command.CommandDefinitions.Should().BeEmpty();
        }
    }
}
