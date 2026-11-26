using Microsoft.EntityFrameworkCore;
using MovieTicketBookingSystemBE.Data;
using MovieTicketBookingSystemBE.Models;
using Stripe;

namespace MovieTicketBookingSystemBE.Services
{
    // Shared logic used by BOTH the confirm endpoint and the webhook:
    // verify the payment with Stripe's data, mark it Paid, create tickets.
    // Safe to call many times (and at the same time) for the same payment.
    public class PaymentFulfillmentService
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<PaymentFulfillmentService> _logger;

        public PaymentFulfillmentService(
            ApplicationDbContext context,
            ILogger<PaymentFulfillmentService> logger)
        {
            _context = context;
            _logger = logger;
        }

        // Returns the Payment if everything is valid, otherwise null.
        public async Task<Payment?> VerifyAndFulfillAsync(PaymentIntent intent)
        {
            // 1. Only continue if Stripe says the money was taken
            if (intent.Status != "succeeded")
                return null;

            // 2. Find OUR payment row using the metadata we saved earlier
            var paymentIdText = intent.Metadata?.GetValueOrDefault("PaymentId");

            if (!int.TryParse(paymentIdText, out int paymentId))
            {
                _logger.LogWarning("PaymentId metadata missing on {Intent}", intent.Id);
                return null;
            }

            var payment = await _context.Payments
                .FirstOrDefaultAsync(p => p.Id == paymentId);

            // 3. Make sure Stripe's data matches our database
            if (payment == null ||
                payment.StripePaymentIntentId != intent.Id ||
                payment.Amount != intent.AmountReceived ||
                !string.Equals(payment.Currency, intent.Currency,
                    StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Payment verification mismatch for {Intent}", intent.Id);
                return null;
            }

            var booking = await _context.Bookings
                .FirstOrDefaultAsync(b => b.Id == payment.BookingId);

            if (booking == null)
            {
                _logger.LogWarning("Booking {Id} not found", payment.BookingId);
                return null;
            }

            // 4. Split "A1, A2, A3" into a clean list of seats
            var seats = (booking.Seats ?? string.Empty)
                .Split(',',
                    StringSplitOptions.RemoveEmptyEntries |
                    StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (seats.Count == 0)
            {
                // Don't say "Paid" when there is nothing to issue tickets for
                _logger.LogWarning("Booking {Id} has no seats", booking.Id);
                return null;
            }

            // 5. Mark as paid
            payment.Status = "Paid";

            // 6. Skip seats that already have a ticket
            var existingSeats = await _context.Tickets
                .Where(t => t.BookingId == booking.Id)
                .Select(t => t.Seats)
                .ToListAsync();

            var existingSeatSet = new HashSet<string>(
                existingSeats, StringComparer.OrdinalIgnoreCase);

            foreach (var seat in seats)
            {
                if (existingSeatSet.Contains(seat))
                    continue;

                _context.Tickets.Add(new Ticket
                {
                    BookingId = booking.Id,
                    Date = booking.Date,
                    Time = booking.Time,
                    Cinemas = booking.Cinemas,
                    Seats = seat,
                    QrToken = Guid.NewGuid().ToString("N"),
                    IsUsed = false
                });

                existingSeatSet.Add(seat);
            }

            //try
            //{
            //    await _context.SaveChangesAsync();
            //}
            //catch (DbUpdateException)
            //{
            //    // The webhook (or the result page) created the tickets a
            //    // moment before us and the unique index rejected our copy.
            //    // That whole save was rolled back, so just mark Paid again.
            //    _logger.LogInformation("Tickets already created by another request.");

            //    _context.ChangeTracker.Clear();

            //    payment = await _context.Payments
            //        .FirstOrDefaultAsync(p => p.Id == paymentId);

            //    if (payment != null && payment.Status != "Paid")
            //    {
            //        payment.Status = "Paid";
            //        await _context.SaveChangesAsync();
            //    }
            //}

            //return payment;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex)
            {
                // Log the REAL reason so we can see it in the API console
                _logger.LogError(ex,
                    "Saving payment/tickets failed for booking {Id}: {Msg}",
                    booking.Id, ex.InnerException?.Message ?? ex.Message);

                _context.ChangeTracker.Clear();

                // Did another request (webhook / result page) already create the tickets?
                var ticketsExist = await _context.Tickets
                    .AnyAsync(t => t.BookingId == booking.Id);

                if (!ticketsExist)
                {
                    // Not a duplicate problem, so a real error. Don't hide it.
                    throw;
                }

                // Tickets exist, so just make sure the payment is marked Paid
                payment = await _context.Payments
                    .FirstOrDefaultAsync(p => p.Id == paymentId);

                if (payment != null && payment.Status != "Paid")
                {
                    payment.Status = "Paid";
                    await _context.SaveChangesAsync();
                }
            }

            return payment;
        }
    }
}