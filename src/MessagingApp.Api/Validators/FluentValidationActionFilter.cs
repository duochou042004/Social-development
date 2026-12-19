using FluentValidation;
using Microsoft.AspNetCore.Mvc.Filters;

namespace MessagingApp.Api.Validators;

// Runs the registered FluentValidation validator of each bound action argument and adds its
// errors to ModelState (T2.3, replaces the deprecated FluentValidation.AspNetCore
// auto-validation). Order -3000 puts it before [ApiController]'s ModelStateInvalidFilter
// (-2000), which then builds the usual 400 ValidationProblemDetails from ModelState, so binding
// errors (such as an implicit Required error for an explicit JSON null) and validator errors
// appear together, as they did before.
public sealed class FluentValidationActionFilter : IAsyncActionFilter, IOrderedFilter
{
    public int Order => -3000;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null)
            {
                continue;
            }

            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (context.HttpContext.RequestServices.GetService(validatorType) is not IValidator validator)
            {
                continue;
            }

            var result = await validator.ValidateAsync(
                new ValidationContext<object>(argument), context.HttpContext.RequestAborted);
            foreach (var error in result.Errors)
            {
                context.ModelState.AddModelError(error.PropertyName, error.ErrorMessage);
            }
        }

        await next();
    }
}
