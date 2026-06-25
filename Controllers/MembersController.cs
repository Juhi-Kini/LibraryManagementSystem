using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.Controllers
{
    [Authorize] // All actions require login
    public class MembersController : Controller
    {
        private readonly ApplicationDbContext _context;

        public MembersController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: Members - Only Admin can view all members
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Index(string searchString, string status, string sortOrder)
        {
            var members = from m in _context.Members
                          select m;

            if (!string.IsNullOrEmpty(searchString))
            {
                members = members.Where(m =>
                    m.Name.Contains(searchString) ||
                    m.Email.Contains(searchString) ||
                    m.Phone.Contains(searchString));
            }

            if (!string.IsNullOrEmpty(status) && status != "all")
            {
                if (status == "active")
                {
                    var activeMemberIds = _context.Borrowings
                        .Where(b => b.Status == "Borrowed")
                        .Select(b => b.MemberID)
                        .Distinct();
                    members = members.Where(m => activeMemberIds.Contains(m.MemberID));
                }
                else if (status == "inactive")
                {
                    var activeMemberIds = _context.Borrowings
                        .Where(b => b.Status == "Borrowed")
                        .Select(b => b.MemberID)
                        .Distinct();
                    members = members.Where(m => !activeMemberIds.Contains(m.MemberID));
                }
            }

            ViewBag.SortOrder = sortOrder;
            ViewBag.SearchString = searchString;
            ViewBag.MemberStatus = status;

            switch (sortOrder)
            {
                case "name_desc":
                    members = members.OrderByDescending(m => m.Name);
                    break;
                case "email_asc":
                    members = members.OrderBy(m => m.Email);
                    break;
                case "email_desc":
                    members = members.OrderByDescending(m => m.Email);
                    break;
                case "newest":
                    members = members.OrderByDescending(m => m.JoinDate);
                    break;
                case "oldest":
                    members = members.OrderBy(m => m.JoinDate);
                    break;
                default:
                    members = members.OrderBy(m => m.Name);
                    break;
            }

            ViewBag.TotalMembers = await _context.Members.CountAsync();
            ViewBag.ActiveMembers = await _context.Borrowings
                .Where(b => b.Status == "Borrowed")
                .Select(b => b.MemberID)
                .Distinct()
                .CountAsync();
            ViewBag.InactiveMembers = ViewBag.TotalMembers - ViewBag.ActiveMembers;

            var result = await members.ToListAsync();
            foreach (var member in result)
            {
                member.Borrowings = await _context.Borrowings
                    .Where(b => b.MemberID == member.MemberID)
                    .ToListAsync();
            }

            return View(result);
        }

        // GET: Members/Details/5 - Only Admin
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var member = await _context.Members
                .Include(m => m.Borrowings)
                .ThenInclude(m => m.Book)
                .FirstOrDefaultAsync(m => m.MemberID == id);

            if (member == null)
            {
                TempData["ErrorMessage"] = "Member not found!";
                return RedirectToAction(nameof(Index));
            }

            return View(member);
        }

        // GET: Members/Create - Users can register themselves, Admin can add anyone
        public IActionResult Create()
        {
            // If user is logged in and not admin, pre-fill email
            if (User.Identity.IsAuthenticated && !User.IsInRole("Admin"))
            {
                var user = _context.Users.FirstOrDefault(u => u.Email == User.Identity.Name);
                if (user != null)
                {
                    ViewBag.UserEmail = user.Email;
                    ViewBag.UserName = user.FullName;
                }
            }
            return View();
        }

        // POST: Members/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Name,Email,Phone,Address")] Member member)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    // For non-admin users, use their logged-in email
                    if (User.Identity.IsAuthenticated && !User.IsInRole("Admin"))
                    {
                        member.Email = User.Identity.Name;
                    }

                    // Check if email already exists
                    var existingMember = await _context.Members
                        .FirstOrDefaultAsync(m => m.Email == member.Email);

                    if (existingMember != null)
                    {
                        ModelState.AddModelError("Email", "Email already exists!");
                        return View(member);
                    }

                    member.JoinDate = DateTime.Now;
                    _context.Add(member);
                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = $"Member '{member.Name}' registered successfully!";

                    if (User.IsInRole("Admin"))
                    {
                        return RedirectToAction(nameof(Index));
                    }
                    return RedirectToAction("Index", "Home");
                }
                catch (Exception ex)
                {
                    TempData["ErrorMessage"] = $"Error registering member: {ex.Message}";
                }
            }
            return View(member);
        }

        // GET: Members/Edit/5 - Only Admin
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var member = await _context.Members.FindAsync(id);
            if (member == null)
            {
                TempData["ErrorMessage"] = "Member not found!";
                return RedirectToAction(nameof(Index));
            }
            return View(member);
        }

        // POST: Members/Edit/5 - Only Admin
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Edit(int id, [Bind("MemberID,Name,Email,Phone,Address,JoinDate")] Member member)
        {
            if (id != member.MemberID)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    var existingMember = await _context.Members
                        .FirstOrDefaultAsync(m => m.Email == member.Email && m.MemberID != member.MemberID);

                    if (existingMember != null)
                    {
                        ModelState.AddModelError("Email", "Email already exists!");
                        return View(member);
                    }

                    _context.Update(member);
                    await _context.SaveChangesAsync();
                    TempData["SuccessMessage"] = $"Member '{member.Name}' updated successfully!";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!MemberExists(member.MemberID))
                    {
                        TempData["ErrorMessage"] = "Member no longer exists!";
                        return RedirectToAction(nameof(Index));
                    }
                    else
                    {
                        throw;
                    }
                }
                catch (Exception ex)
                {
                    TempData["ErrorMessage"] = $"Error updating member: {ex.Message}";
                    return View(member);
                }
                return RedirectToAction(nameof(Index));
            }
            return View(member);
        }

        // GET: Members/Delete/5 - Only Admin
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var member = await _context.Members
                .Include(m => m.Borrowings)
                .FirstOrDefaultAsync(m => m.MemberID == id);

            if (member == null)
            {
                TempData["ErrorMessage"] = "Member not found!";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.HasBorrowings = member.Borrowings != null && member.Borrowings.Count > 0;
            ViewBag.BorrowingsCount = member.Borrowings?.Count ?? 0;

            return View(member);
        }

        // POST: Members/Delete/5 - Only Admin
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var member = await _context.Members
                .Include(m => m.Borrowings)
                .FirstOrDefaultAsync(m => m.MemberID == id);

            if (member == null)
            {
                TempData["ErrorMessage"] = "Member not found!";
                return RedirectToAction(nameof(Index));
            }

            if (member.Borrowings != null && member.Borrowings.Count > 0)
            {
                TempData["ErrorMessage"] = $"Cannot delete '{member.Name}' because they have {member.Borrowings.Count} borrowing record(s). Please return all books first.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                _context.Members.Remove(member);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"Member '{member.Name}' deleted successfully!";
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Error deleting member: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }

        private bool MemberExists(int id)
        {
            return _context.Members.Any(e => e.MemberID == id);
        }
    }
}