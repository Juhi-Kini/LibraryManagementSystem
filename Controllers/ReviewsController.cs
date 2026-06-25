using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace LibraryManagementSystem.Controllers
{
    [Authorize]
    public class ReviewsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public ReviewsController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: Reviews/Book/5
        public async Task<IActionResult> BookReviews(int bookId)
        {
            var book = await _context.Books
                .Include(b => b.Reviews)
                .ThenInclude(r => r.User)
                .FirstOrDefaultAsync(b => b.BookID == bookId);

            if (book == null)
            {
                return NotFound();
            }

            ViewBag.Book = book;
            ViewBag.AverageRating = book.Reviews != null && book.Reviews.Any()
                ? book.Reviews.Average(r => r.Rating).ToString("F1")
                : "0";
            ViewBag.TotalReviews = book.Reviews?.Count ?? 0;

            return View(book.Reviews?.OrderByDescending(r => r.ReviewDate).ToList() ?? new List<BookReview>());
        }

        // GET: Reviews/Create/5
        [HttpGet]
        public async Task<IActionResult> Create(int bookId)
        {
            var book = await _context.Books.FindAsync(bookId);
            if (book == null)
            {
                return NotFound();
            }

            ViewBag.Book = book;
            return View();
        }

        // POST: Reviews/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(int bookId, int rating, string? comment)
        {
            try
            {
                var user = await _userManager.GetUserAsync(User);
                if (user == null)
                {
                    TempData["ErrorMessage"] = "User not found!";
                    return RedirectToAction("Index", "Books");
                }

                var book = await _context.Books.FindAsync(bookId);
                if (book == null)
                {
                    TempData["ErrorMessage"] = "Book not found!";
                    return RedirectToAction("Index", "Books");
                }

                // Check if user already reviewed this book
                var existingReview = await _context.BookReviews
                    .FirstOrDefaultAsync(r => r.BookId == bookId && r.UserId == user.Id);

                if (existingReview != null)
                {
                    TempData["ErrorMessage"] = "You have already reviewed this book!";
                    return RedirectToAction("Details", "Books", new { id = bookId });
                }

                var review = new BookReview
                {
                    BookId = bookId,
                    UserId = user.Id,
                    Rating = rating,
                    Comment = comment,
                    ReviewDate = DateTime.Now,
                    IsApproved = true // Auto-approve all reviews
                };

                _context.BookReviews.Add(review);
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = "Your review has been submitted successfully!";
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error submitting review: {ex.Message}";
            }

            return RedirectToAction("Details", "Books", new { id = bookId });
        }

        // GET: Reviews/Edit/5
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var review = await _context.BookReviews
                .Include(r => r.Book)
                .Include(r => r.User)
                .FirstOrDefaultAsync(r => r.ReviewId == id);

            if (review == null)
            {
                return NotFound();
            }

            // Check if user owns this review or is Admin
            var user = await _userManager.GetUserAsync(User);
            if (review.UserId != user.Id && !User.IsInRole("Admin"))
            {
                TempData["ErrorMessage"] = "You can only edit your own reviews!";
                return RedirectToAction("Details", "Books", new { id = review.BookId });
            }

            ViewBag.Book = review.Book;
            return View(review);
        }

        // POST: Reviews/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("ReviewId,BookId,UserId,Rating,Comment,ReviewDate,IsApproved")] BookReview review)
        {
            if (id != review.ReviewId)
            {
                return NotFound();
            }

            try
            {
                var existingReview = await _context.BookReviews.FindAsync(id);
                if (existingReview == null)
                {
                    return NotFound();
                }

                // Check if user owns this review or is Admin
                var user = await _userManager.GetUserAsync(User);
                if (existingReview.UserId != user.Id && !User.IsInRole("Admin"))
                {
                    TempData["ErrorMessage"] = "You can only edit your own reviews!";
                    return RedirectToAction("Details", "Books", new { id = existingReview.BookId });
                }

                // Update only the fields that can be changed
                existingReview.Rating = review.Rating;
                existingReview.Comment = review.Comment;
                existingReview.ReviewDate = DateTime.Now;

                // If user is not Admin, set back to pending for approval
                if (!User.IsInRole("Admin"))
                {
                    existingReview.IsApproved = false;
                }

                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Review updated successfully!";
                return RedirectToAction("Details", "Books", new { id = existingReview.BookId });
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error updating review: {ex.Message}";
                return RedirectToAction("Details", "Books", new { id = review.BookId });
            }
        }

        // GET: Reviews/Delete/5
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int id)
        {
            var review = await _context.BookReviews
                .Include(r => r.Book)
                .Include(r => r.User)
                .FirstOrDefaultAsync(r => r.ReviewId == id);

            if (review == null)
            {
                return NotFound();
            }

            return View(review);
        }

        // POST: Reviews/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var review = await _context.BookReviews.FindAsync(id);
            if (review != null)
            {
                var bookId = review.BookId;
                _context.BookReviews.Remove(review);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Review deleted successfully!";
                return RedirectToAction("Details", "Books", new { id = bookId });
            }

            return RedirectToAction("Index", "Books");
        }

        // GET: Reviews/Approve/5
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Approve(int id)
        {
            var review = await _context.BookReviews.FindAsync(id);
            if (review != null)
            {
                review.IsApproved = true;
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Review approved successfully!";
                return RedirectToAction("Details", "Books", new { id = review.BookId });
            }

            return RedirectToAction("Index", "Books");
        }

        // GET: Reviews/Pending
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Pending()
        {
            var pendingReviews = await _context.BookReviews
                .Include(r => r.Book)
                .Include(r => r.User)
                .Where(r => !r.IsApproved)
                .OrderByDescending(r => r.ReviewDate)
                .ToListAsync();

            return View(pendingReviews);
        }
    }
}