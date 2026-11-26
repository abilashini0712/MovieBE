using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MovieTicketBookingSystemBE.Data;
using MovieTicketBookingSystemBE.DTO.PaymentDto;
using MovieTicketBookingSystemBE.Models;
using MovieTicketBookingSystemBE.Services;
using Stripe;

namespace MovieTicketBookingSystemBE.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class PaymentController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _configuration;
        private readonly PaymentFulfillmentService _fulfillment;

        public PaymentController(
            ApplicationDbContext context,
            IConfiguration configuration,
            PaymentFulfillmentService fulfillment)
        {
            _context = context;
            _configuration = configuration;
            _fulfillment = fulfillment;
        }

        // STEP 1: called when the payment page opens.
        // Creates a PaymentIntent and returns what the browser needs.
        [HttpPost("create-payment-intent")]
        public async Task<IActionResult> CreatePaymentIntent(
            CreateStripeCheckoutDto dto)
        {
            var booking = await _context.Bookings
                .FirstOrDefaultAsync(b => b.Id == dto.BookingId);

            if (booking == null)
                return NotFound("Booking not found.");

            if (booking.Tickets <= 0)
                return BadRequest("Invalid ticket quantity.");

            // Price comes from SERVER config - never trust the browser for it
            var priceText = _configuration["TicketPricing:PricePerTicketMinorUnits"];

            if (!long.TryParse(priceText, out long pricePerTicket) || pricePerTicket <= 0)
                return StatusCode(500, "Ticket pricing is not configured.");

            var currency = _configuration["TicketPricing:Currency"] ?? "usd";

            long totalAmount;
            try
            {
                totalAmount = checked(pricePerTicket * booking.Tickets);
            }
            catch (OverflowException)
            {
                return BadRequest("Invalid payment amount.");
            }

            var secretKey = _configuration["Stripe:SecretKey"];
            var publishableKey = _configuration["Stripe:PublishableKey"];

            if (string.IsNullOrWhiteSpace(secretKey) ||
                string.IsNullOrWhiteSpace(publishableKey))
                return StatusCode(500, "Stripe is not configured.");

            StripeConfiguration.ApiKey = secretKey;
            var intentService = new PaymentIntentService();

            // If the user refreshes the page, reuse the unfinished PaymentIntent
            // instead of creating a new one every time.
            var pendingPayment = await _context.Payments.FirstOrDefaultAsync(p =>
                p.BookingId == booking.Id &&
                p.Status == "Pending" &&
                p.StripePaymentIntentId != "");

            if (pendingPayment != null)
            {
                var existing = await intentService
                    .GetAsync(pendingPayment.StripePaymentIntentId);

                if (existing.Amount == totalAmount &&
                    existing.Status != "succeeded" &&
                    existing.Status != "canceled")
                {
                    return Ok(new
                    {
                        clientSecret = existing.ClientSecret,
                        publishableKey,
                        amount = totalAmount,
                        currency
                    });
                }
            }

            // Save our own payment row first so we have an Id for the metadata
            var payment = new Payment
            {
                BookingId = booking.Id,
                Amount = totalAmount,
                Currency = currency,
                Status = "Pending"
            };

            _context.Payments.Add(payment);
            await _context.SaveChangesAsync();

            var options = new PaymentIntentCreateOptions
            {
                Amount = totalAmount,
                Currency = currency,

                // Lets Stripe show every payment method enabled in your dashboard
                AutomaticPaymentMethods =
                    new PaymentIntentAutomaticPaymentMethodsOptions
                    {
                        Enabled = true
                    },

                Metadata = new Dictionary<string, string>
                {
                    ["PaymentId"] = payment.Id.ToString(),
                    ["BookingId"] = booking.Id.ToString()
                }
            };

            var intent = await intentService.CreateAsync(options);

            payment.StripePaymentIntentId = intent.Id;
            await _context.SaveChangesAsync();

            return Ok(new
            {
                clientSecret = intent.ClientSecret,
                publishableKey,
                amount = totalAmount,
                currency
            });
        }

        // Optional: check status from your own database
        [HttpGet("status/{paymentIntentId}")]
        public async Task<IActionResult> GetPaymentStatus(string paymentIntentId)
        {
            var payment = await _context.Payments
                .FirstOrDefaultAsync(p => p.StripePaymentIntentId == paymentIntentId);

            if (payment == null)
                return NotFound("Payment not found.");

            return Ok(new { status = payment.Status, bookingId = payment.BookingId });
        }

        // STEP 2: called by /paymentResult after Stripe redirects back.
        // We ask Stripe directly, so a user can't fake a "paid" result.
        [HttpPost("confirm-payment/{paymentIntentId}")]
        public async Task<IActionResult> ConfirmPayment(string paymentIntentId)
        {
            try
            {
                var secretKey = _configuration["Stripe:SecretKey"];

                if (string.IsNullOrWhiteSpace(secretKey))
                    return StatusCode(500, "Stripe is not configured.");

                StripeConfiguration.ApiKey = secretKey;

                var intent = await new PaymentIntentService().GetAsync(paymentIntentId);

                // Not paid yet (still processing or failed)
                if (intent.Status != "succeeded")
                {
                    return Ok(new { status = "Pending", bookingId = 0 });
                }

                var payment = await _fulfillment.VerifyAndFulfillAsync(intent);

                if (payment == null)
                    return BadRequest("Payment verification failed.");

                return Ok(new { status = "Paid", bookingId = payment.BookingId });
            }
            catch (StripeException ex)
            {
                return StatusCode(502,
                    "Unable to verify payment with Stripe: " + ex.Message);
            }
        }
    }
}