using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.Controllers
{
    [Authorize] // All actions require login
    public class BorrowingsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public BorrowingsController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: Borrowings
        public async Task<IActionResult> Index(string status)
        {
            var borrowings = _context.Borrowings
                .Include(b => b.Book)
                .Include(b => b.Member)
                .AsQueryable();

            // If user is not Admin, only show their own borrowings
            if (!User.IsInRole("Admin"))
            {
                var currentUser = await _userManager.FindByEmailAsync(User.Identity.Name);
                var currentMember = await _context.Members
                    .FirstOrDefaultAsync(m => m.Email == currentUser.Email);

                if (currentMember != null)
                {
                    borrowings = borrowings.Where(b => b.MemberID == currentMember.MemberID);
                }
                else
                {
                    // User hasn't registered as a member yet
                    TempData["ErrorMessage"] = "Please register as a member first!";
                    return View(new List<Borrowing>());
                }
            }

            if (!string.IsNullOrEmpty(status) && status != "All")
            {
                borrowings = borrowings.Where(b => b.Status == status);
            }

            ViewBag.StatusFilter = status;
            ViewBag.BorrowedCount = await borrowings.CountAsync(b => b.Status == "Borrowed");
            ViewBag.ReturnedCount = await borrowings.CountAsync(b => b.Status == "Returned");

            return View(await borrowings.OrderByDescending(b => b.BorrowDate).ToListAsync());
        }

        // GET: Borrowings/Create
        public async Task<IActionResult> Create()
        {
            // Only show books that are available
            ViewBag.Books = await _context.Books
                .Where(b => b.AvailableQuantity > 0)
                .OrderBy(b => b.Title)
                .ToListAsync();

            // For non-admin, only show themselves as member
            if (!User.IsInRole("Admin"))
            {
                var currentUser = await _userManager.FindByEmailAsync(User.Identity.Name);
                var currentMember = await _context.Members
                    .FirstOrDefaultAsync(m => m.Email == currentUser.Email);

                if (currentMember != null)
                {
                    ViewBag.SelectedMemberId = currentMember.MemberID;
                    ViewBag.Members = new List<Member> { currentMember };
                }
                else
                {
                    TempData["ErrorMessage"] = "Please register as a member first!";
                    return RedirectToAction("Create", "Members");
                }
            }
            else
            {
                ViewBag.Members = await _context.Members
                    .OrderBy(m => m.Name)
                    .ToListAsync();
            }

            return View();
        }

        // POST: Borrowings/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(int bookId, int memberId, DateTime dueDate)
        {
            if (bookId == 0 || memberId == 0)
            {
                TempData["ErrorMessage"] = "Please select both a book and a member!";
                return RedirectToAction(nameof(Create));
            }

            if (dueDate <= DateTime.Now)
            {
                TempData["ErrorMessage"] = "Due date must be in the future!";
                return RedirectToAction(nameof(Create));
            }

            try
            {
                // For non-admin, force memberId to be the logged-in user's member ID
                if (!User.IsInRole("Admin"))
                {
                    var currentUser = await _userManager.FindByEmailAsync(User.Identity.Name);
                    var currentMember = await _context.Members
                        .FirstOrDefaultAsync(m => m.Email == currentUser.Email);

                    if (currentMember == null)
                    {
                        TempData["ErrorMessage"] = "Please register as a member first!";
                        return RedirectToAction("Create", "Members");
                    }
                    memberId = currentMember.MemberID;
                }

                // Check if book is available
                var selectedBook = await _context.Books.FindAsync(bookId);
                if (selectedBook == null || selectedBook.AvailableQuantity <= 0)
                {
                    TempData["ErrorMessage"] = "Book is not available!";
                    return RedirectToAction(nameof(Create));
                }

                // Check if member exists
                var selectedMember = await _context.Members.FindAsync(memberId);
                if (selectedMember == null)
                {
                    TempData["ErrorMessage"] = "Member not found!";
                    return RedirectToAction(nameof(Create));
                }

                // Check if member has already borrowed this book
                var existingBorrowing = await _context.Borrowings
                    .FirstOrDefaultAsync(b => b.BookID == bookId &&
                                             b.MemberID == memberId &&
                                             b.Status == "Borrowed");

                if (existingBorrowing != null)
                {
                    TempData["ErrorMessage"] = $"'{selectedMember.Name}' has already borrowed '{selectedBook.Title}' and hasn't returned it!";
                    return RedirectToAction(nameof(Create));
                }

                // Check if member has too many books (limit 5)
                var activeBorrowings = await _context.Borrowings
                    .CountAsync(b => b.MemberID == memberId && b.Status == "Borrowed");

                if (activeBorrowings >= 5)
                {
                    TempData["ErrorMessage"] = $"{selectedMember.Name} has reached the maximum limit of 5 books!";
                    return RedirectToAction(nameof(Create));
                }

                // Create borrowing record
                var newBorrowing = new Borrowing
                {
                    BookID = bookId,
                    MemberID = memberId,
                    BorrowDate = DateTime.Now,
                    DueDate = dueDate,
                    Status = "Borrowed"
                };

                // Update book availability
                selectedBook.AvailableQuantity--;

                _context.Add(newBorrowing);
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = $"'{selectedBook.Title}' borrowed by '{selectedMember.Name}' successfully! Due date: {dueDate:dd MMM yyyy}";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error borrowing book: {ex.Message}";
                return RedirectToAction(nameof(Create));
            }
        }

        // GET: Borrowings/Return/5
        public async Task<IActionResult> Return(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var borrowingRecord = await _context.Borrowings
                .Include(b => b.Book)
                .Include(b => b.Member)
                .FirstOrDefaultAsync(m => m.BorrowID == id);

            if (borrowingRecord == null)
            {
                TempData["ErrorMessage"] = "Borrowing record not found!";
                return RedirectToAction(nameof(Index));
            }

            if (borrowingRecord.Status == "Returned")
            {
                TempData["ErrorMessage"] = "This book has already been returned!";
                return RedirectToAction(nameof(Index));
            }

            // Check if user has permission to return this book
            if (!User.IsInRole("Admin"))
            {
                var currentUser = await _userManager.FindByEmailAsync(User.Identity.Name);
                if (borrowingRecord.Member.Email != currentUser.Email)
                {
                    TempData["ErrorMessage"] = "You can only return books you borrowed!";
                    return RedirectToAction(nameof(Index));
                }
            }

            // Calculate fine if overdue
            if (DateTime.Now > borrowingRecord.DueDate)
            {
                var daysLate = (DateTime.Now - borrowingRecord.DueDate).Days;
                borrowingRecord.FineAmount = daysLate * 10;
                ViewBag.DaysLate = daysLate;
            }

            return View(borrowingRecord);
        }

        // POST: Borrowings/Return/5
        [HttpPost, ActionName("Return")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReturnConfirmed(int id)
        {
            var borrowingRecord = await _context.Borrowings
                .Include(b => b.Book)
                .FirstOrDefaultAsync(b => b.BorrowID == id);

            if (borrowingRecord == null || borrowingRecord.Status == "Returned")
            {
                TempData["ErrorMessage"] = "Invalid borrowing record!";
                return RedirectToAction(nameof(Index));
            }

            // Check if user has permission to return this book
            if (!User.IsInRole("Admin"))
            {
                var currentUser = await _userManager.FindByEmailAsync(User.Identity.Name);
                var currentMember = await _context.Members
                    .FirstOrDefaultAsync(m => m.Email == currentUser.Email);

                if (borrowingRecord.MemberID != currentMember?.MemberID)
                {
                    TempData["ErrorMessage"] = "You can only return books you borrowed!";
                    return RedirectToAction(nameof(Index));
                }
            }

            try
            {
                // Calculate fine if any
                if (DateTime.Now > borrowingRecord.DueDate)
                {
                    var daysLate = (DateTime.Now - borrowingRecord.DueDate).Days;
                    borrowingRecord.FineAmount = daysLate * 10;
                }

                borrowingRecord.ReturnDate = DateTime.Now;
                borrowingRecord.Status = "Returned";

                // Update book availability
                if (borrowingRecord.Book != null)
                {
                    borrowingRecord.Book.AvailableQuantity++;
                }

                await _context.SaveChangesAsync();

                var fineMessage = borrowingRecord.FineAmount > 0
                    ? $" Fine: ${borrowingRecord.FineAmount:F2}"
                    : " No fine.";

                TempData["SuccessMessage"] = $"Book '{borrowingRecord.Book?.Title}' returned successfully!{fineMessage}";
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error returning book: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }

        // GET: Borrowings/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var borrowingRecord = await _context.Borrowings
                .Include(b => b.Book)
                .Include(b => b.Member)
                .FirstOrDefaultAsync(m => m.BorrowID == id);

            if (borrowingRecord == null)
            {
                TempData["ErrorMessage"] = "Borrowing record not found!";
                return RedirectToAction(nameof(Index));
            }

            // Non-admin users can only see their own borrowing details
            if (!User.IsInRole("Admin"))
            {
                var currentUser = await _userManager.FindByEmailAsync(User.Identity.Name);
                var currentMember = await _context.Members
                    .FirstOrDefaultAsync(m => m.Email == currentUser.Email);

                if (borrowingRecord.MemberID != currentMember?.MemberID)
                {
                    TempData["ErrorMessage"] = "You can only view your own borrowing records!";
                    return RedirectToAction(nameof(Index));
                }
            }

            return View(borrowingRecord);
        }
    }
}