using BasePoint.Core.Application.Dtos.Input;
using BasePoint.Core.Extensions;
using BasePoint.Core.Shared;
using FluentValidation;

namespace BasePoint.Core.Application.Dtos.Validators
{
    public class GetPaginatedResultsInputValidator : AbstractValidator<GetPaginatedResultsInput>
    {
        public GetPaginatedResultsInputValidator()
            : this(Constants.DefaultMaxItemsPerPage)
        {
        }

        public GetPaginatedResultsInputValidator(int maxItemsPerPage)
        {
            RuleFor(x => x.PageNumber)
                .GreaterThanOrEqualTo(1)
                .WithMessage(Constants.ErrorMessages.PageNumberMustBeGreaterThanOrEqualToOne);

            RuleFor(x => x.ItemsPerPage)
                .GreaterThanOrEqualTo(1)
                .WithMessage(Constants.ErrorMessages.ItemsPerPageMustBeGreaterThanOrEqualToOne);

            RuleFor(x => x.ItemsPerPage)
                .LessThanOrEqualTo(maxItemsPerPage)
                .WithMessage(Constants.ErrorMessages.ItemsPerPageMustBeLessThanOrEqualToMaximum.Format(maxItemsPerPage));

            RuleForEach(x => x.Filters)
                .SetValidator(new SearchFilterInputValidator());
        }
    }
}