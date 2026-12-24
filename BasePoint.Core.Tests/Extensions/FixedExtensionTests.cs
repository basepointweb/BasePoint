using BasePoint.Core.Domain.Entities;
using BasePoint.Core.Exceptions;
using BasePoint.Core.Extensions;
using FluentAssertions;
using Xunit;

namespace BasePoint.Core.Tests.Extensions
{
    public class FixedExtensionTests
    {
        private const string Message = "101;Invalid.";

        private class Sample : BaseEntity
        {
        }

        [Theory]
        [InlineData("first last", "last")]
        [InlineData("first last  ", "last")]
        [InlineData("single", "single")]
        [InlineData("   ", "")]
        public void LastWord_Text_ReturnsTheLastWord(string text, string expected)
        {
            text.LastWord().Should().Be(expected);
        }

        [Theory]
        [InlineData(10.0, 4.0, 2.5)]
        [InlineData(10.0, 0.0, 0.0)]
        [InlineData(null, 4.0, 0.0)]
        [InlineData(10.0, null, 0.0)]
        public void DivideBy_NullableValues_ReturnsTheQuotient(double? dividend, double? divisor, double expected)
        {
            ((decimal?)dividend).DivideBy((decimal?)divisor).Should().Be((decimal)expected);
        }

        [Fact]
        public void ShortestAndLongestString_Values_ReturnTheRightOne()
        {
            string[] values = ["aa", "a", "aaa"];

            values.ShortestString().Should().Be("a");
            values.LongestString().Should().Be("aaa");
        }

        [Theory]
        [InlineData(0, 24)]
        [InlineData(1, 27)]
        [InlineData(5, 31)]
        public void AddWorkingDays_FromFriday_SkipsTheWeekend(int days, int expectedDay)
        {
            var friday = new DateTime(2025, 1, 24);

            friday.AddWorkingDays(days).Should().Be(new DateTime(2025, 1, expectedDay));
        }

        [Fact]
        public void FormatWithHour_Afternoon_Uses24HourClock()
        {
            var date = new DateTime(2025, 1, 24, 15, 30, 5);

            date.ToBrazilianFormatWithHour().Should().EndWith("15:30:05");
            date.ToAmericanFormatWithHour().Should().EndWith("15:30:05");
        }

        [Fact]
        public void CompoundInterestYearly_MonthlyCompounding_AppliesTheRatePerPeriod()
        {
            1000m.CompoundInterestYearly(0.12m, 1).Should().BeApproximately(1126.83m, 0.01m);
        }

        [Fact]
        public void ThrowInvalidInputIfDoesNotMatch_SingleEntity_ThrowsOnlyWithoutMatch()
        {
            var entity = new Sample();

            entity.Invoking(x => x.ThrowInvalidInputIfDoesNotMatch(_ => true, Message)).Should().NotThrow();
            entity.Invoking(x => x.ThrowInvalidInputIfDoesNotMatch(_ => false, Message))
                .Should().Throw<InvalidInputException>();
        }

        [Fact]
        public void ThrowInvalidInputIfIsHasItems_WithItems_ThrowsInvalidInput()
        {
            var entities = new[] { new Sample() };

            entities.Invoking(x => x.ThrowInvalidInputIfIsHasItems(Message)).Should().Throw<InvalidInputException>();
        }

        [Theory]
        [InlineData(-1, false)]
        [InlineData(0, true)]
        [InlineData(1, false)]
        public void ThrowIfEqualsZero_Value_ThrowsOnlyForZero(int value, bool throws)
        {
            var action = () => ValidationException.ThrowIfEqualsZero(value, Message);

            if (throws)
                action.Should().Throw<ValidationException>();
            else
                action.Should().NotThrow();
        }
    }
}
