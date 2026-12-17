
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MovieTicketBookingSystemBE.Models
{
    public class CartItemModel
    {
        [Key]
        public int Id { get; set; }

        public int UserId { get; set; }

        public int SnackId { get; set; }

        public int Quantity { get; set; } = 1;

        [ForeignKey(nameof(SnackId))]
        public SnackModel? Snack { get; set; }
    }
}
