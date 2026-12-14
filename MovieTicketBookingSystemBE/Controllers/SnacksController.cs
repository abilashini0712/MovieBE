using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
// TODO: change these two usings to match your backend project
using MovieTicketBookingSystemBE.Data;
using MovieTicketBookingSystemBE.Models;

namespace MovieTicketBookingSystemBE.Controllers
{
    // URL: https://localhost:7218/api/Snacks
    [Route("api/[controller]")]
    [ApiController]
    public class SnacksController : ControllerBase
    {
        // TODO: use the same DbContext class name that your CardsController uses
        private readonly ApplicationDbContext _context;

        public SnacksController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET api/Snacks  -> all snacks (used by the Snacks page and Manage Snacks page)
        [HttpGet]
        public async Task<ActionResult<IEnumerable<SnackModel>>> GetSnacks()
        {
            return await _context.Snacks.ToListAsync();
        }

        // POST api/Snacks  -> add a new snack
        [HttpPost]
        public async Task<ActionResult<SnackModel>> AddSnack(SnackModel snack)
        {
            snack.Id = 0; // let the database create the Id
            _context.Snacks.Add(snack);
            await _context.SaveChangesAsync();
            return Ok(snack);
        }

        // PUT api/Snacks/5  -> update an existing snack
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateSnack(int id, SnackModel snack)
        {
            if (id != snack.Id) return BadRequest();

            var existing = await _context.Snacks.FindAsync(id);
            if (existing == null) return NotFound();

            existing.Name = snack.Name;
            existing.Price = snack.Price;

            // Only replace the image if a new one was sent
            if (snack.Image != null && snack.Image.Length > 0)
                existing.Image = snack.Image;

            await _context.SaveChangesAsync();
            return NoContent();
        }

        // DELETE api/Snacks/5  -> delete a snack
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteSnack(int id)
        {
            var snack = await _context.Snacks.FindAsync(id);
            if (snack == null) return NotFound();

            _context.Snacks.Remove(snack);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}