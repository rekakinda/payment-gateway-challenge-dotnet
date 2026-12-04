using Microsoft.AspNetCore.Mvc;

using PaymentGateway.Api.Bank;
using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class PaymentsController : ControllerBase
{
    private readonly PaymentsRepository _paymentsRepository;
    private readonly PaymentService _paymentService;
    private readonly ILogger<PaymentsController> _logger;

    public PaymentsController(
        PaymentsRepository paymentsRepository,
        PaymentService paymentService,
        ILogger<PaymentsController> logger)
    {
        _paymentsRepository = paymentsRepository;
        _paymentService = paymentService;
        _logger = logger;
    }

    [HttpPost]
    [ProducesResponseType<PostPaymentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    public async Task<ActionResult<PostPaymentResponse>> PostPaymentAsync(
        PostPaymentRequest request,
        CancellationToken cancellationToken)
    {
        PaymentProcessingResult result;
        try
        {
            result = await _paymentService.ProcessAsync(request, cancellationToken);
        }
        catch (BankUnavailableException exception)
        {
            _logger.LogWarning(exception, "Payment could not be processed because the acquiring bank is unavailable.");
            return Problem(
                statusCode: StatusCodes.Status502BadGateway,
                title: "Acquiring bank unavailable",
                detail: "The acquiring bank could not be reached or did not respond in time. The payment may not have been processed.");
        }

        if (result.Payment is null)
        {
            foreach ((string field, string message) in result.Errors)
            {
                ModelState.AddModelError(field, message);
            }

            return (ActionResult)RejectedPaymentResponse.Create(ControllerContext);
        }

        return Ok(PostPaymentResponse.From(result.Payment));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<GetPaymentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public ActionResult<GetPaymentResponse> GetPayment(Guid id)
    {
        Payment? payment = _paymentsRepository.Get(id);

        if (payment is null)
        {
            return NotFound();
        }

        return Ok(GetPaymentResponse.From(payment));
    }
}
