using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;

using PaymentGateway.Api.Enums;

namespace PaymentGateway.Api.Models.Responses;

public static class RejectedPaymentResponse
{
    public static IActionResult Create(ActionContext context)
    {
        ProblemDetailsFactory problemDetailsFactory = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();

        ValidationProblemDetails problem = problemDetailsFactory.CreateValidationProblemDetails(
            context.HttpContext,
            context.ModelState,
            StatusCodes.Status400BadRequest,
            title: "Payment rejected");
        problem.Extensions["paymentStatus"] = nameof(PaymentStatus.Rejected);

        return new BadRequestObjectResult(problem)
        {
            ContentTypes = { "application/problem+json" }
        };
    }
}
