using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Book> Books { get; set; }
        public DbSet<Member> Members { get; set; }
        public DbSet<Borrowing> Borrowings { get; set; }
        public DbSet<BookReview> BookReviews { get; set; } // NEW

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Existing configurations
            modelBuilder.Entity<Borrowing>()
                .HasOne(b => b.Book)
                .WithMany(b => b.Borrowings)
                .HasForeignKey(b => b.BookID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Borrowing>()
                .HasOne(b => b.Member)
                .WithMany(m => m.Borrowings)
                .HasForeignKey(b => b.MemberID)
                .OnDelete(DeleteBehavior.Restrict);

            // NEW: Review configuration
            modelBuilder.Entity<BookReview>()
                .HasOne(r => r.Book)
                .WithMany(b => b.Reviews)
                .HasForeignKey(r => r.BookId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<BookReview>()
                .HasOne(r => r.User)
                .WithMany()
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // Seed data with ImagePath
            modelBuilder.Entity<Book>().HasData(
                new Book
                {
                    BookID = 1,
                    Title = "The Great Gatsby",
                    Author = "F. Scott Fitzgerald",
                    ISBN = "978-0-7432-7356-5",
                    Genre = "Fiction",
                    Quantity = 3,
                    AvailableQuantity = 3,
                    CreatedDate = new DateTime(2024, 1, 1),
                    ImagePath = "/images/default-book.jpg"
                },
                new Book
                {
                    BookID = 2,
                    Title = "To Kill a Mockingbird",
                    Author = "Harper Lee",
                    ISBN = "978-0-06-112008-4",
                    Genre = "Fiction",
                    Quantity = 2,
                    AvailableQuantity = 2,
                    CreatedDate = new DateTime(2024, 1, 2),
                    ImagePath = "/images/default-book.jpg"
                },
                new Book
                {
                    BookID = 3,
                    Title = "1984",
                    Author = "George Orwell",
                    ISBN = "978-0-452-28423-4",
                    Genre = "Dystopian",
                    Quantity = 4,
                    AvailableQuantity = 4,
                    CreatedDate = new DateTime(2024, 1, 3),
                    ImagePath = "/images/default-book.jpg"
                },
                new Book
                {
                    BookID = 4,
                    Title = "Pride and Prejudice",
                    Author = "Jane Austen",
                    ISBN = "978-0-14-143951-8",
                    Genre = "Romance",
                    Quantity = 2,
                    AvailableQuantity = 2,
                    CreatedDate = new DateTime(2024, 1, 4),
                    ImagePath = "/images/default-book.jpg"
                },
                new Book
                {
                    BookID = 5,
                    Title = "The Hobbit",
                    Author = "J.R.R. Tolkien",
                    ISBN = "978-0-547-92822-7",
                    Genre = "Fantasy",
                    Quantity = 3,
                    AvailableQuantity = 3,
                    CreatedDate = new DateTime(2024, 1, 5),
                    ImagePath = "/images/default-book.jpg"
                }
            );
        }
    }
}