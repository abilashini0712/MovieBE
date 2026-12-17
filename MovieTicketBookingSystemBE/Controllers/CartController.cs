
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MovieTicketBookingSystemBE.Data;
using MovieTicketBookingSystemBE.Models;

namespace MovieTicketBookingSystemBE.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CartController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public CartController(ApplicationDbContext context)
        {
            _context = context;
        }

        // POST: api/Cart
        // Add snack to cart
        [HttpPost]
        public async Task<IActionResult> AddToCart(CartItemModel request)
        {
            if (request.Quantity <= 0)
                return BadRequest("Quantity must be greater than zero.");

            // Check whether the snack exists
            var snack = await _context.Snacks
                .FirstOrDefaultAsync(x => x.Id == request.SnackId);

            if (snack == null)
                return NotFound("Snack not found.");

            // Check whether this user already has this snack
            var existingItem = await _context.CartItems
                .FirstOrDefaultAsync(x =>
                    x.UserId == request.UserId &&
                    x.SnackId == request.SnackId);

            if (existingItem != null)
            {
                // Increase existing quantity
                existingItem.Quantity += request.Quantity;
            }
            else
            {
                // Create a new cart item
                var cartItem = new CartItemModel
                {
                    UserId = request.UserId,
                    SnackId = request.SnackId,
                    Quantity = request.Quantity
                };

                _context.CartItems.Add(cartItem);
            }

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Snack added to cart successfully."
            });
        }

        // GET: api/Cart/11
        // Get cart items for one user
        [HttpGet("{userId}")]
        public async Task<IActionResult> GetCart(int userId)
        {
            var cartItems = await _context.CartItems
                .Include(x => x.Snack)
                .Where(x => x.UserId == userId)
                .ToListAsync();

            return Ok(cartItems);
        }

        // PUT: api/Cart/quantity
        // Update snack quantity
        [HttpPut("quantity")]
        public async Task<IActionResult> UpdateQuantity(
            int id, int quantity)
        {
            if (quantity <= 0)
                return BadRequest("Quantity must be greater than zero.");

            var item = await _context.CartItems.FindAsync(id);

            if (item == null)
                return NotFound("Cart item not found.");

            item.Quantity = quantity;

            await _context.SaveChangesAsync();

            return Ok("Cart quantity updated.");
        }

        // DELETE: api/Cart/5
        // Remove one cart item
        [HttpDelete("{id}")]
        public async Task<IActionResult> RemoveCartItem(int id)
        {
            var item = await _context.CartItems.FindAsync(id);

            if (item == null)
                return NotFound("Cart item not found.");

            _context.CartItems.Remove(item);

            await _context.SaveChangesAsync();

            return Ok("Cart item removed.");
        }

        // DELETE: api/Cart/clear/11
        // Clear one user's cart
        [HttpDelete("clear/{userId}")]
        public async Task<IActionResult> ClearCart(int userId)
        {
            var items = await _context.CartItems
                .Where(x => x.UserId == userId)
                .ToListAsync();

            _context.CartItems.RemoveRange(items);

            await _context.SaveChangesAsync();

            return Ok("Cart cleared successfully.");
        }
    }
}
