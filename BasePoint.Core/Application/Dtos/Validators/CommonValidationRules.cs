using BasePoint.Core.Extensions;
using FluentValidation;
using System.Text.RegularExpressions;

namespace BasePoint.Core.Application.Dtos.Validators
{
    /// <summary>
    /// Rules repeated by input validators. In the messages, "{0}" receives the value sent when it is invalid,
    /// and the limit when it is too long.
    /// </summary>
    public static class CommonValidationRules
    {
        public const string EmailPattern = @"^[^\s@]+@[^\s@]+\.[^\s@]+$";

        // Without backtracking, a huge value does not hold the request.
        private static readonly Regex EmailRegex = new(EmailPattern, RegexOptions.NonBacktracking);

        /// <summary>Text that cannot be empty, nor only spaces, with a maximum length.</summary>
        public static IRuleBuilderOptions<T, string> RequiredText<T>(
            this IRuleBuilder<T, string> rule,
            int maximumLength,
            string invalidMessage,
            string maximumLengthMessage)
        {
            return rule
                .NotEmpty()
                .WithMessage((_, value) => invalidMessage.Format(value))
                .MaximumLength(maximumLength)
                .WithMessage(maximumLengthMessage.Format(maximumLength));
        }

        /// <summary>Required e-mail with a maximum length. Spaces around it are accepted.</summary>
        public static IRuleBuilderOptions<T, string> ValidEmail<T>(
            this IRuleBuilder<T, string> rule,
            int maximumLength,
            string invalidMessage,
            string maximumLengthMessage)
        {
            return rule
                .Must(value => value is not null && EmailRegex.IsMatch(value.Trim()))
                .WithMessage((_, value) => invalidMessage.Format(value))
                .MaximumLength(maximumLength)
                .WithMessage(maximumLengthMessage.Format(maximumLength));
        }

        /// <summary>Id that cannot be empty.</summary>
        public static IRuleBuilderOptions<T, Guid> ValidId<T>(this IRuleBuilder<T, Guid> rule, string invalidMessage)
        {
            return rule
                .Must(id => id.IsValid())
                .WithMessage((_, id) => invalidMessage.Format(id));
        }

        /// <summary>Id that cannot be null or empty.</summary>
        public static IRuleBuilderOptions<T, Guid?> ValidId<T>(this IRuleBuilder<T, Guid?> rule, string invalidMessage)
        {
            return rule
                .Must(id => id.IsValid())
                .WithMessage((_, id) => invalidMessage.Format(id));
        }
    }
}
