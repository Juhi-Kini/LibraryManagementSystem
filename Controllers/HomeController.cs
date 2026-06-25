using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LibraryManagementSystem.Data;

namespace LibraryManagementSystem.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;

        public HomeController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            // Get counts for dashboard
            ViewBag.TotalBooks = await _context.Books.CountAsync();
            ViewBag.TotalMembers = await _context.Members.CountAsync();
            ViewBag.TotalBorrowings = await _context.Borrowings.CountAsync();
            ViewBag.ActiveBorrowings = await _context.Borrowings
                .CountAsync(b => b.Status == "Borrowed");

            // Get recent borrowings (last 5)
            var recentBorrowings = await _context.Borrowings
                .Include(b => b.Book)
                .Include(b => b.Member)
                .OrderByDescending(b => b.BorrowDate)
                .Take(5)
                .ToListAsync();

            // Get overdue borrowings count
            ViewBag.OverdueCount = await _context.Borrowings
                .CountAsync(b => b.Status == "Borrowed" && b.DueDate < DateTime.Now);

            return View(recentBorrowings);
        }

        public IActionResult Privacy()
        {
            return View();
        }
    }
}