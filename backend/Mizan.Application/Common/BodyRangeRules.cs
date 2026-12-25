using FluentValidation;
using Mizan.Domain.Body;

namespace Mizan.Application.Common;

public static class BodyRangeRules
{
    /// <summary>Holds a measurement that was given to its range; the message names the value and the range.</summary>
    public static IRuleBuilderOptions<T, decimal?> Within<T>(this IRuleBuilder<T, decimal?> rule, BodyRange range) =>
        rule.Must(value => value is not { } given || range.Contains(given))
            .WithMessage((_, value) => range.Problem(value.GetValueOrDefault()));
}
