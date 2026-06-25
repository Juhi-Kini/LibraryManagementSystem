using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LibraryManagementSystem.Models
{
    public class Book
    {
        [Key]
        public int BookID { get; set; }

        [Required(ErrorMessage = "Title is required")]
        [StringLength(200, MinimumLength = 2)]
        [Display(Name = "Book Title")]
        public string Title { get; set; } = string.Empty;

        [Required(ErrorMessage = "Author is required")]
        [StringLength(100)]
        [Display(Name = "Author")]
        public string Author { get; set; } = string.Empty;

        [StringLength(20)]
        [Display(Name = "ISBN")]
        public string? ISBN { get; set; }

        [StringLength(50)]
        [Display(Name = "Genre")]
        public string? Genre { get; set; }

        [Range(1, 100)]
        [Display(Name = "Total Quantity")]
        public int Quantity { get; set; }

        [Display(Name = "Available Quantity")]
        public int AvailableQuantity { get; set; }

        [Display(Name = "Added Date")]
        [DataType(DataType.DateTime)]
        public DateTime CreatedDate { get; set; } = DateTime.Now;

        [Display(Name = "Cover Image")]
        public string? ImagePath { get; set; }

        [NotMapped]
        [Display(Name = "Upload Cover Image")]
        public IFormFile? ImageFile { get; set; }

        // Navigation properties
        public ICollection<Borrowing> Borrowings { get; set; } = new List<Borrowing>();

        // NEW: Reviews navigation
        public ICollection<BookReview> Reviews { get; set; } = new List<BookReview>();

        // Calculated properties (not stored in database)
        [NotMapped]
        public double AverageRating
        {
            get
            {
                if (Reviews == null || !Reviews.Any()) return 0;
                return Reviews.Average(r => r.Rating);
            }
        }

        [NotMapped]
        public int TotalReviews => Reviews?.Count ?? 0;
    }
}