using System.ComponentModel.DataAnnotations;

// TODO: change this namespace to match your backend project's Models namespace
namespace MovieTicketBookingSystemBE.Models
{
    // One row in the "Snacks" table
    public class SnackModel
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string Name { get; set; } = string.Empty;

        // Price is now a number (not a string like "200.RS")
        public decimal Price { get; set; }

        // Image is stored as bytes in the database (same idea as your movies)
        public byte[]? Image { get; set; }
    }
}