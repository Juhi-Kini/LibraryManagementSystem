using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using OfficeOpenXml;
using OfficeOpenXml.Style;

namespace LibraryManagementSystem.Controllers
{
    [Authorize]
    public class BooksController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _webHostEnvironment;

        public BooksController(ApplicationDbContext context, IWebHostEnvironment webHostEnvironment)
        {
            _context = context;
            _webHostEnvironment = webHostEnvironment;
        }

        // GET: Books - Everyone can view (even without login)
        [AllowAnonymous]
        public async Task<IActionResult> Index(string searchString, string genre, string sortOrder)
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

            ViewBag.SortOrder = sortOrder;
            ViewBag.SearchString = searchString;
            ViewBag.SelectedGenre = genre;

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
                case "oldest":
                    books = books.OrderBy(b => b.CreatedDate);
                    break;
                default:
                    books = books.OrderBy(b => b.Title);
                    break;
            }

            // Load reviews for each book to display average rating
            var bookList = await books.ToListAsync();
            foreach (var book in bookList)
            {
                book.Reviews = await _context.BookReviews
                    .Where(r => r.BookId == book.BookID && r.IsApproved)
                    .ToListAsync();
            }

            return View(bookList);
        }

        // GET: Books/Details/5 - Everyone can view
        [AllowAnonymous]
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var book = await _context.Books
                .Include(b => b.Borrowings)
                .ThenInclude(b => b.Member)
                .Include(b => b.Reviews)  // ✅ Load reviews
                .ThenInclude(r => r.User)  // ✅ Load user who wrote the review
                .FirstOrDefaultAsync(m => m.BookID == id);

            if (book == null)
            {
                TempData["ErrorMessage"] = "Book not found!";
                return RedirectToAction(nameof(Index));
            }

            return View(book);
        }

        // GET: Books/Create - Only Admin
        [Authorize(Roles = "Admin")]
        public IActionResult Create()
        {
            return View();
        }

        // POST: Books/Create - Only Admin
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Create(Book book)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    // Handle image upload
                    if (book.ImageFile != null && book.ImageFile.Length > 0)
                    {
                        string uploadsFolder = Path.Combine(_webHostEnvironment.WebRootPath, "images", "books");
                        Directory.CreateDirectory(uploadsFolder);

                        string uniqueFileName = Guid.NewGuid().ToString() + "_" + book.ImageFile.FileName;
                        string filePath = Path.Combine(uploadsFolder, uniqueFileName);

                        using (var fileStream = new FileStream(filePath, FileMode.Create))
                        {
                            await book.ImageFile.CopyToAsync(fileStream);
                        }

                        book.ImagePath = "/images/books/" + uniqueFileName;
                    }
                    else
                    {
                        book.ImagePath = "/images/default-book.jpg";
                    }

                    book.AvailableQuantity = book.Quantity;
                    book.CreatedDate = DateTime.Now;
                    _context.Add(book);
                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = $"Book '{book.Title}' added successfully!";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    TempData["ErrorMessage"] = $"Error adding book: {ex.Message}";
                }
            }
            return View(book);
        }

        // GET: Books/Edit/5 - Only Admin
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var book = await _context.Books.FindAsync(id);
            if (book == null)
            {
                TempData["ErrorMessage"] = "Book not found!";
                return RedirectToAction(nameof(Index));
            }
            return View(book);
        }

        // POST: Books/Edit/5 - Only Admin
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Edit(int id, Book book)
        {
            if (id != book.BookID)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    // Handle image upload if new image is provided
                    if (book.ImageFile != null && book.ImageFile.Length > 0)
                    {
                        // Delete old image if not default
                        if (!string.IsNullOrEmpty(book.ImagePath) &&
                            book.ImagePath != "/images/default-book.jpg")
                        {
                            string oldImagePath = Path.Combine(_webHostEnvironment.WebRootPath,
                                book.ImagePath.TrimStart('/'));
                            if (System.IO.File.Exists(oldImagePath))
                            {
                                System.IO.File.Delete(oldImagePath);
                            }
                        }

                        // Upload new image
                        string uploadsFolder = Path.Combine(_webHostEnvironment.WebRootPath, "images", "books");
                        Directory.CreateDirectory(uploadsFolder);

                        string uniqueFileName = Guid.NewGuid().ToString() + "_" + book.ImageFile.FileName;
                        string filePath = Path.Combine(uploadsFolder, uniqueFileName);

                        using (var fileStream = new FileStream(filePath, FileMode.Create))
                        {
                            await book.ImageFile.CopyToAsync(fileStream);
                        }

                        book.ImagePath = "/images/books/" + uniqueFileName;
                    }

                    // Validate: AvailableQuantity cannot exceed Quantity
                    if (book.AvailableQuantity > book.Quantity)
                    {
                        ModelState.AddModelError("AvailableQuantity", "Available quantity cannot exceed total quantity.");
                        return View(book);
                    }

                    _context.Update(book);
                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = $"Book '{book.Title}' updated successfully!";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!BookExists(book.BookID))
                    {
                        TempData["ErrorMessage"] = "Book no longer exists!";
                        return RedirectToAction(nameof(Index));
                    }
                    else
                    {
                        throw;
                    }
                }
                catch (Exception ex)
                {
                    TempData["ErrorMessage"] = $"Error updating book: {ex.Message}";
                    return View(book);
                }
                return RedirectToAction(nameof(Index));
            }
            return View(book);
        }

        // GET: Books/Delete/5 - Only Admin
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var book = await _context.Books
                .Include(b => b.Borrowings)
                .FirstOrDefaultAsync(m => m.BookID == id);

            if (book == null)
            {
                TempData["ErrorMessage"] = "Book not found!";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.HasBorrowings = book.Borrowings != null && book.Borrowings.Count > 0;
            ViewBag.BorrowingsCount = book.Borrowings?.Count ?? 0;

            return View(book);
        }

        // POST: Books/Delete/5 - Only Admin
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var book = await _context.Books
                .Include(b => b.Borrowings)
                .FirstOrDefaultAsync(b => b.BookID == id);

            if (book == null)
            {
                TempData["ErrorMessage"] = "Book not found!";
                return RedirectToAction(nameof(Index));
            }

            if (book.Borrowings != null && book.Borrowings.Count > 0)
            {
                TempData["ErrorMessage"] = $"Cannot delete '{book.Title}' because it has {book.Borrowings.Count} borrowing record(s). Please return all copies first.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                // Delete image file if not default
                if (!string.IsNullOrEmpty(book.ImagePath) &&
                    book.ImagePath != "/images/default-book.jpg")
                {
                    string imagePath = Path.Combine(_webHostEnvironment.WebRootPath,
                        book.ImagePath.TrimStart('/'));
                    if (System.IO.File.Exists(imagePath))
                    {
                        System.IO.File.Delete(imagePath);
                    }
                }

                _context.Books.Remove(book);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"Book '{book.Title}' deleted successfully!";
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error deleting book: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }

        // GET: Books/ExportToExcel
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> ExportToExcel()
        {
            var books = await _context.Books.ToListAsync();

            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Books");

                // Headers
                worksheet.Cells[1, 1].Value = "ID";
                worksheet.Cells[1, 2].Value = "Title";
                worksheet.Cells[1, 3].Value = "Author";
                worksheet.Cells[1, 4].Value = "ISBN";
                worksheet.Cells[1, 5].Value = "Genre";
                worksheet.Cells[1, 6].Value = "Total";
                worksheet.Cells[1, 7].Value = "Available";

                // Style headers
                using (var range = worksheet.Cells[1, 1, 1, 7])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightBlue);
                }

                // Data
                int row = 2;
                foreach (var book in books)
                {
                    worksheet.Cells[row, 1].Value = book.BookID;
                    worksheet.Cells[row, 2].Value = book.Title;
                    worksheet.Cells[row, 3].Value = book.Author;
                    worksheet.Cells[row, 4].Value = book.ISBN;
                    worksheet.Cells[row, 5].Value = book.Genre;
                    worksheet.Cells[row, 6].Value = book.Quantity;
                    worksheet.Cells[row, 7].Value = book.AvailableQuantity;
                    row++;
                }

                // Auto-fit columns
                worksheet.Cells[1, 1, row - 1, 7].AutoFitColumns();

                var stream = new MemoryStream();
                package.SaveAs(stream);
                stream.Position = 0;

                string fileName = $"Books_Export_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
                return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
            }
        }

        private bool BookExists(int id)
        {
            return _context.Books.Any(e => e.BookID == id);
        }
    }
}