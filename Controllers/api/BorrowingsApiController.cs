using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    public class BorrowingsApiController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public BorrowingsApiController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: api/Borrowings
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Borrowing>>> GetBorrowings(
            [FromQuery] string? status,
            [FromQuery] int? memberId,
            [FromQuery] int? bookId)
        {
            var borrowings = _context.Borrowings
                .Include(b => b.Book)
                .Include(b => b.Member)
                .AsQueryable();

            if (!string.IsNullOrEmpty(status) && status != "All")
            {
                borrowings = borrowings.Where(b => b.Status == status);
            }

            if (memberId.HasValue && memberId.Value > 0)
            {
                borrowings = borrowings.Where(b => b.MemberID == memberId.Value);
            }

            if (bookId.HasValue && bookId.Value > 0)
            {
                borrowings = borrowings.Where(b => b.BookID == bookId.Value);
            }

            return await borrowings.OrderByDescending(b => b.BorrowDate).ToListAsync();
        }

        // GET: api/Borrowings/5
        [HttpGet("{id}")]
        public async Task<ActionResult<Borrowing>> GetBorrowing(int id)
        {
            var borrowing = await _context.Borrowings
                .Include(b => b.Book)
                .Include(b => b.Member)
                .FirstOrDefaultAsync(m => m.BorrowID == id);

            if (borrowing == null)
            {
                return NotFound();
            }

            return borrowing;
        }

        // GET: api/Borrowings/Member/5
        [HttpGet("Member/{memberId}")]
        public async Task<ActionResult<IEnumerable<Borrowing>>> GetBorrowingsByMember(int memberId)
        {
            var borrowings = await _context.Borrowings
                .Include(b => b.Book)
                .Include(b => b.Member)
                .Where(b => b.MemberID == memberId)
                .OrderByDescending(b => b.BorrowDate)
                .ToListAsync();

            return borrowings;
        }

        // GET: api/Borrowings/Book/5
        [HttpGet("Book/{bookId}")]
        public async Task<ActionResult<IEnumerable<Borrowing>>> GetBorrowingsByBook(int bookId)
        {
            var borrowings = await _context.Borrowings
                .Include(b => b.Book)
                .Include(b => b.Member)
                .Where(b => b.BookID == bookId)
                .OrderByDescending(b => b.BorrowDate)
                .ToListAsync();

            return borrowings;
        }

        // POST: api/Borrowings
        [HttpPost]
        public async Task<ActionResult<Borrowing>> PostBorrowing([FromBody] BorrowRequest request)
        {
            try
            {
                // Validate request
                if (request.BookId == 0 || request.MemberId == 0)
                {
                    return BadRequest(new { error = "Book and Member are required" });
                }

                // Check if book is available
                var book = await _context.Books.FindAsync(request.BookId);
                if (book == null)
                {
                    return BadRequest(new { error = "Book not found" });
                }

                if (book.AvailableQuantity <= 0)
                {
                    return BadRequest(new { error = "Book is not available" });
                }

                // Check if member exists
                var member = await _context.Members.FindAsync(request.MemberId);
                if (member == null)
                {
                    return BadRequest(new { error = "Member not found" });
                }

                // Check if member has already borrowed this book
                var existingBorrowing = await _context.Borrowings
                    .FirstOrDefaultAsync(b => b.BookID == request.BookId &&
                                             b.MemberID == request.MemberId &&
                                             b.Status == "Borrowed");

                if (existingBorrowing != null)
                {
                    return BadRequest(new { error = "Member has already borrowed this book" });
                }

                // Check if member has reached limit (5 books)
                var activeBorrowings = await _context.Borrowings
                    .CountAsync(b => b.MemberID == request.MemberId && b.Status == "Borrowed");

                if (activeBorrowings >= 5)
                {
                    return BadRequest(new { error = "Member has reached maximum limit of 5 books" });
                }

                // Create borrowing
                var borrowing = new Borrowing
                {
                    BookID = request.BookId,
                    MemberID = request.MemberId,
                    BorrowDate = DateTime.Now,
                    DueDate = request.DueDate ?? DateTime.Now.AddDays(14),
                    Status = "Borrowed"
                };

                book.AvailableQuantity--;

                _context.Borrowings.Add(borrowing);
                await _context.SaveChangesAsync();

                return CreatedAtAction(nameof(GetBorrowing), new { id = borrowing.BorrowID }, borrowing);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        // PUT: api/Borrowings/Return/5
        [HttpPut("Return/{id}")]
        public async Task<IActionResult> ReturnBook(int id)
        {
            var borrowing = await _context.Borrowings
                .Include(b => b.Book)
                .FirstOrDefaultAsync(b => b.BorrowID == id);

            if (borrowing == null)
            {
                return BadRequest(new { error = "Borrowing record not found" });
            }

            if (borrowing.Status == "Returned")
            {
                return BadRequest(new { error = "Book has already been returned" });
            }

            try
            {
                // Calculate fine if any
                if (DateTime.Now > borrowing.DueDate)
                {
                    var daysLate = (DateTime.Now - borrowing.DueDate).Days;
                    borrowing.FineAmount = daysLate * 10;
                }

                borrowing.ReturnDate = DateTime.Now;
                borrowing.Status = "Returned";

                if (borrowing.Book != null)
                {
                    borrowing.Book.AvailableQuantity++;
                }

                await _context.SaveChangesAsync();

                return Ok(new
                {
                    message = "Book returned successfully",
                    fine = borrowing.FineAmount,
                    bookTitle = borrowing.Book?.Title
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        // GET: api/Borrowings/Statistics
        [HttpGet("Statistics")]
        public async Task<ActionResult<object>> GetBorrowingStatistics()
        {
            var stats = new
            {
                TotalBorrowings = await _context.Borrowings.CountAsync(),
                ActiveBorrowings = await _context.Borrowings.CountAsync(b => b.Status == "Borrowed"),
                ReturnedBorrowings = await _context.Borrowings.CountAsync(b => b.Status == "Returned"),
                OverdueBorrowings = await _context.Borrowings.CountAsync(b => b.Status == "Borrowed" && b.DueDate < DateTime.Now),
                TotalFines = await _context.Borrowings.SumAsync(b => b.FineAmount),
                AverageFine = await _context.Borrowings.Where(b => b.FineAmount > 0).AverageAsync(b => b.FineAmount)
            };

            return stats;
        }

        // GET: api/Borrowings/Overdue
        [HttpGet("Overdue")]
        public async Task<ActionResult<IEnumerable<Borrowing>>> GetOverdueBorrowings()
        {
            var overdue = await _context.Borrowings
                .Include(b => b.Book)
                .Include(b => b.Member)
                .Where(b => b.Status == "Borrowed" && b.DueDate < DateTime.Now)
                .OrderBy(b => b.DueDate)
                .ToListAsync();

            return overdue;
        }
    }

    // Request DTO for borrowing
    public class BorrowRequest
    {
        public int BookId { get; set; }
        public int MemberId { get; set; }
        public DateTime? DueDate { get; set; }
    }
}