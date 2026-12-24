using BasePoint.Core.Domain.Entities;
using BasePoint.Core.Domain.Enumerators;
using BasePoint.Core.Domain.Interceptors;
using FluentAssertions;
using Xunit;

namespace BasePoint.Core.Tests.Domain.Interceptors
{
    public class ShortMethodNameTests
    {
        public class EntityWithShortMethod : BaseEntity
        {
            public virtual int Add() => 1;
        }

        [Fact]
        public void DoInvoke_MethodNameShorterThanFourCharacters_CallsTheMethod()
        {
            var entity = new EntityWithShortMethod();
            entity.SetStateAsUnchanged();
            var proxy = new EntityStateControlInterceptor(entity).CreateEntityWihStateControl(entity);

            var result = proxy.Add();

            result.Should().Be(1);
            proxy.State.Should().Be(EntityState.Unchanged);
        }
    }
}
