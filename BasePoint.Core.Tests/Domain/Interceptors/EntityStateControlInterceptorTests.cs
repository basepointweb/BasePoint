using BasePoint.Core.Domain.Entities;
using BasePoint.Core.Domain.Enumerators;
using BasePoint.Core.Domain.Interceptors;
using BasePoint.Core.Exceptions;
using FluentAssertions;
using Xunit;

namespace BasePoint.Core.Tests.Domain.Interceptors
{
    public class EntityStateControlInterceptorTests
    {
        public class EntityWithRule : BaseEntity
        {
            public virtual string SampleName { get; set; }

            public virtual void BreakRule()
            {
                throw new ValidationException("005;The rule was broken.");
            }
        }

        [Fact]
        public void DoInvoke_EntityMethodThrows_ThrowsOriginalException()
        {
            //Arrange
            var entity = new EntityWithRule();

            entity.SetStateAsUnchanged();

            var proxy = new EntityStateControlInterceptor(entity).CreateEntityWihStateControl(entity);

            //Act
            var act = () => proxy.BreakRule();

            //Assert
            act.Should().ThrowExactly<ValidationException>()
                .Which.Errors.Should().ContainSingle(e => e.Message == "The rule was broken.");
        }

        [Fact]
        public void DoInvoke_NullPropertyReceivesValue_EntityIsUpdatedAndReturnsPropertyToPersist()
        {
            //Arrange
            var entity = new EntityWithRule();

            entity.SetStateAsUnchanged();

            var proxy = new EntityStateControlInterceptor(entity).CreateEntityWihStateControl(entity);

            //Act
            proxy.SampleName = "Updated Name";

            //Assert
            proxy.State.Should().Be(EntityState.Updated);
            proxy.GetPropertiesToPersist().Should().Contain("SampleName", "Updated Name");
        }
    }
}
