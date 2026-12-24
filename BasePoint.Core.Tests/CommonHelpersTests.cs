using BasePoint.Core.Application.Dtos.Validators;
using BasePoint.Core.Domain.Entities;
using BasePoint.Core.Domain.Enumerators;
using BasePoint.Core.Extensions;
using BasePoint.Core.Testing;
using BasePoint.Core.UnitOfWork.Interfaces;
using FluentAssertions;
using FluentValidation;
using Moq;
using Xunit;

namespace BasePoint.Core.Tests
{
    public class CommonHelpersTests
    {
        public record SampleInput(string Name = "Sample", string Email = "a@b.com", Guid Id = default, Guid? ParentId = null);

        public class SampleEntity : BaseEntity
        {
            public virtual string Name { get; set; }
        }

        private class SampleInputValidator : AbstractValidator<SampleInput>
        {
            public SampleInputValidator()
            {
                RuleFor(x => x.Name).RequiredText(10, "100;Name '{0}' is invalid.", "101;Name maximum length is {0}.");
                RuleFor(x => x.Email).ValidEmail(10, "102;E-mail '{0}' is invalid.", "103;E-mail maximum length is {0}.");
                RuleFor(x => x.Id).ValidId("104;Id '{0}' is invalid.");
                RuleFor(x => x.ParentId).ValidId("105;Parent is invalid.");
            }
        }

        private static IEnumerable<string> Errors(SampleInput input) =>
            new SampleInputValidator().Validate(input).Errors.Select(x => x.ErrorMessage);

        private static SampleInput ValidInput() => new(Id: Guid.NewGuid(), ParentId: Guid.NewGuid());

        [Fact]
        public void Validate_ValidInput_HasNoErrors()
        {
            Errors(ValidInput()).Should().BeEmpty();
        }

        [Theory]
        [InlineData(null, "100;Name '' is invalid.")]
        [InlineData("   ", "100;Name '   ' is invalid.")]
        [InlineData("12345678901", "101;Name maximum length is 10.")]
        public void RequiredText_InvalidValue_ReturnsItsMessage(string name, string expected)
        {
            Errors(ValidInput() with { Name = name }).Should().Equal(expected);
        }

        [Theory]
        [InlineData(null, "102;E-mail '' is invalid.")]
        [InlineData("a@b", "102;E-mail 'a@b' is invalid.")]
        [InlineData("a b@c.com", "102;E-mail 'a b@c.com' is invalid.")]
        [InlineData("abcdef@b.com", "103;E-mail maximum length is 10.")]
        public void ValidEmail_InvalidValue_ReturnsItsMessage(string email, string expected)
        {
            Errors(ValidInput() with { Email = email }).Should().Equal(expected);
        }

        [Fact]
        public void ValidId_EmptyOrNull_ReturnsItsMessages()
        {
            Errors(ValidInput() with { Id = Guid.Empty, ParentId = null })
                .Should().Equal($"104;Id '{Guid.Empty}' is invalid.", "105;Parent is invalid.");
        }

        [Theory]
        [InlineData(null, null)]
        [InlineData("abc", "abc")]
        [InlineData("abcde", "abcde")]
        [InlineData("abcdef", "abcd…")]
        [InlineData("abc😀ef", "abc…")]
        public void Truncate_ReturnsTheTextWithinTheLength(string value, string expected)
        {
            value.Truncate(5).Should().Be(expected);
        }

        [Theory]
        [InlineData(null, null)]
        [InlineData("  John.Doe@Example.COM ", "john.doe@example.com")]
        public void NormalizeEmail_TrimsAndLowers(string email, string expected)
        {
            email.NormalizeEmail().Should().Be(expected);
        }

        [Fact]
        public void ToDateTime_ReturnsTheDateAtMidnight()
        {
            DateOnly? date = new DateOnly(2026, 12, 24);

            date?.ToDateTime().Should().Be(new DateTime(2026, 12, 24));
        }

        [Fact]
        public async Task SetupSave_ReturnsSuccessOrFailure()
        {
            var success = new Mock<IUnitOfWork>().SetupSaveSuccess();
            var failure = new Mock<IUnitOfWork>().SetupSaveFailure("Failed");

            (await success.Object.SaveChangesAsync()).Success.Should().BeTrue();
            (await failure.Object.SaveChangesAsync()).Should().BeEquivalentTo(new { Success = false, Message = "Failed" });
        }

        [Fact]
        public async Task SetupInvalid_ValidateAndThrow_Fails()
        {
            var validator = new Mock<IValidator<SampleInput>>().SetupInvalid("999;Input is invalid.");

            Action validate = () => validator.Object.ValidateAndThrow(new SampleInput());
            Func<Task> validateAsync = () => validator.Object.ValidateAndThrowAsync(new SampleInput());

            validate.Should().Throw<ValidationException>().Which.Errors.Single().ErrorMessage.Should().Be("999;Input is invalid.");
            await validateAsync.Should().ThrowAsync<ValidationException>();
        }

        [Fact]
        public void AsLoaded_SetsTheEntityAsUnchanged()
        {
            var entity = new SampleEntity { Name = "Sample" }.AsLoaded();

            entity.State.Should().Be(EntityState.Unchanged);
            entity.PersistedValues.Should().ContainKey(nameof(SampleEntity.Name));
        }
    }
}
