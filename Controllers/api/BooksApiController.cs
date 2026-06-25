using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    public class BooksApiController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public BooksApiController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: api/Books
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Book>>> GetBooks(
            [FromQuery] string? searchString,
            [FromQuery] string? genre,
            [FromQuery] string? sortOrder)
        {
            var books = from b in _context.Books
                        select b;

            if (!string.IsNullOrEmpty(searchString))
            {
                books = books.Where(b =>
                    b.Title.Contains(searchString) ||
                    b.Author.Contains(searchString) ||
                    b.ISBN.Contains(searchString));
            }

            if (!string.IsNullOrEmpty(genre))
            {
                books = books.Where(b => b.Genre == genre);
            }

            switch (sortOrder)
            {
                case "title_desc":
                    books = books.OrderByDescending(b => b.Title);
                    break;
                case "author_asc":
                    books = books.OrderBy(b => b.Author);
                    break;
                case "author_desc":
                    books = books.OrderByDescending(b => b.Author);
                    break;
                case "availability":
                    books = books.OrderBy(b => b.AvailableQuantity);
                    break;
                case "newest":
                    books = books.OrderByDescending(b => b.CreatedDate);
                    break;
                default:
                    books = books.OrderBy(b => b.Title);
                    break;
            }

            return await books.ToListAsync();
        }

        // GET: api/Books/5
        [HttpGet("{id}")]
        public async Task<ActionResult<Book>> GetBook(int id)
        {
            var book = await _context.Books
                .Include(b => b.Borrowings)
                .ThenInclude(b => b.Member)
                .FirstOrDefaultAsync(m => m.BookID == id);

            if (book == null)
            {
                return NotFound();
            }

            return book;
        }

        // POST: api/Books
        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<ActionResult<Book>> PostBook(Book book)
        {
            try
            {
                // Validate
                if (string.IsNullOrEmpty(book.Title) || string.IsNullOrEmpty(book.Author))
                {
                    return BadRequest(new { error = "Title and Author are required" });
                }

                book.AvailableQuantity = book.Quantity;
                book.CreatedDate = DateTime.Now;
                _context.Books.Add(book);
                await _context.SaveChangesAsync();

                return CreatedAtAction(nameof(GetBook), new { id = book.BookID }, book);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        // PUT: api/Books/5
        [HttpPut("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> PutBook(int id, Book book)
        {
            if (id != book.BookID)
            {
                return BadRequest(new { error = "ID mismatch" });
            }

            try
            {
                // Validate: AvailableQuantity cannot exceed Quantity
                if (book.AvailableQuantity > book.Quantity)
                {
                    return BadRequest(new { error = "Available quantity cannot exceed total quantity" });
                }

                _context.Entry(book).State = EntityState.Modified;
                await _context.SaveChangesAsync();
                return Ok(book);
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!BookExists(id))
                {
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        // DELETE: api/Books/5
        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteBook(int id)
        {
            var book = await _context.Books
                .Include(b => b.Borrowings)
                .FirstOrDefaultAsync(b => b.BookID == id);

            if (book == null)
            {
                return NotFound();
            }

            if (book.Borrowings != null && book.Borrowings.Count > 0)
            {
                return BadRequest(new { error = "Cannot delete book with active borrowings" });
            }

            _context.Books.Remove(book);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        // GET: api/Books/Genres
        [HttpGet("Genres")]
        public async Task<ActionResult<IEnumerable<string>>> GetGenres()
        {
            var genres = await _context.Books
                .Select(b => b.Genre)
                .Distinct()
                .Where(g => g != null)
                .ToListAsync();

            return genres;
        }

        // GET: api/Books/Statistics
        [HttpGet("Statistics")]
        public async Task<ActionResult<object>> GetStatistics()
        {
            var stats = new
            {
                TotalBooks = await _context.Books.CountAsync(),
                TotalMembers = await _context.Members.CountAsync(),
                TotalBorrowings = await _context.Borrowings.CountAsync(),
                ActiveBorrowings = await _context.Borrowings.CountAsync(b => b.Status == "Borrowed"),
                OverdueBorrowings = await _context.Borrowings.CountAsync(b => b.Status == "Borrowed" && b.DueDate < DateTime.Now),
                BookGenres = await _context.Books.Select(b => b.Genre).Distinct().CountAsync()
            };

            return stats;
        }

        // GET: api/Books/TopBorrowed
        [HttpGet("TopBorrowed")]
        public async Task<ActionResult<IEnumerable<object>>> GetTopBorrowed([FromQuery] int count = 5)
        {
            var topBooks = await _context.Borrowings
                .Include(b => b.Book)
                .GroupBy(b => b.BookID)
                .Select(g => new
                {
                    BookId = g.Key,
                    Title = g.First().Book.Title,
                    Author = g.First().Book.Author,
                    BorrowCount = g.Count()
                })
                .OrderByDescending(g => g.BorrowCount)
                .Take(count)
                .ToListAsync();

            return topBooks;
        }

        private bool BookExists(int id)
        {
            return _context.Books.Any(e => e.BookID == id);
        }
    }
}