
using Microsoft.EntityFrameworkCore;
using MovieTicketBookingSystemBE.Models;

namespace MovieTicketBookingSystemBE.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Register> Registers { get; set; }
       
        public DbSet<Login> Logins { get; set; }

        public DbSet<Movie> Movies { get; set; }

        public DbSet<Booking> Bookings { get; set; }

        public DbSet<Payment> Payments { get; set; }

        public DbSet<Ticket> Tickets { get; set; }

        public DbSet<Contact> Contacts { get; set; }

        public DbSet<SnackModel> Snacks { get; set; }

        public DbSet<CartItemModel> CartItems { get; set; }


        protected override void OnModelCreating(
           ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Ticket>()
                .HasIndex(t => t.QrToken)
                .IsUnique();

            modelBuilder.Entity<Ticket>()
                .HasOne(t => t.Booking)
                .WithMany()
                .HasForeignKey(t => t.BookingId);

            // One ticket per seat per booking. The database itself blocks duplicates.
            modelBuilder.Entity<Ticket>()
                .HasIndex(t => new { t.BookingId, t.Seats })
                .IsUnique();
        }

    }
}

