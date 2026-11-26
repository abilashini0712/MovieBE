using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MovieTicketBookingSystemBE.Services;
using Stripe;

namespace MovieTicketBookingSystemBE.Controllers
{
    [ApiController]
    [Route("api/stripe-webhook")]
    public class StripeWebhookController : ControllerBase
    {
        private readonly IConfiguration _configuration;
        private readonly PaymentFulfillmentService _fulfillment;

        public StripeWebhookController(
            IConfiguration configuration,
            PaymentFulfillmentService fulfillment)
        {
            _configuration = configuration;
            _fulfillment = fulfillment;
        }

        [HttpPost]
        [AllowAnonymous] // Stripe calls this, not a logged-in user
        public async Task<IActionResult> HandleWebhook()
        {
            var json = await new StreamReader(HttpContext.Request.Body).ReadToEndAsync();
            var signature = Request.Headers["Stripe-Signature"].ToString();
            var webhookSecret = _configuration["Stripe:WebhookSecret"];

            if (string.IsNullOrWhiteSpace(webhookSecret))
                return StatusCode(500, "Webhook is not configured.");

            Event stripeEvent;

            try
            {
                // Checks the signature, proving the request really came from Stripe
                stripeEvent = EventUtility.ConstructEvent(json, signature, webhookSecret);
            }
            catch (StripeException)
            {
                return BadRequest("Invalid Stripe signature.");
            }

            // We only care about successful payments
            if (stripeEvent.Type != "payment_intent.succeeded")
                return Ok();

            var intent = stripeEvent.Data.Object as PaymentIntent;

            if (intent == null)
                return Ok();

            var payment = await _fulfillment.VerifyAndFulfillAsync(intent);

            if (payment == null)
                return BadRequest("Payment verification failed.");

            return Ok();
        }
    }
}