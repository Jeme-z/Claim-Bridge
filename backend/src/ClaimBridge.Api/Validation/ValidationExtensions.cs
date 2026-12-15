using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace ClaimBridge.Api.Validation;

public static class ValidationExtensions
{
    public static async Task<ActionResult?> ValidateRequestAsync<T>(
        this ControllerBase controller,
        IValidator<T> validator,
        T model,
        CancellationToken ct = default)
    {
        var result = await validator.ValidateAsync(model, ct);
        if (result.IsValid)
        {
            return null;
        }

        var modelState = new ModelStateDictionary();
        foreach (var error in result.Errors)
        {
            modelState.AddModelError(error.PropertyName, error.ErrorMessage);
        }

        return controller.ValidationProblem(modelState);
    }
}
