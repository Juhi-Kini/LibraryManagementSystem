using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin")]
    public class MembersApiController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public MembersApiController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: api/Members
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Member>>> GetMembers(
            [FromQuery] string? searchString,
            [FromQuery] string? status)
        {
            var members = _context.Members
                .Include(m => m.Borrowings)
                .AsQueryable();

            if (!string.IsNullOrEmpty(searchString))
            {
                members = members.Where(m =>
                    m.Name.Contains(searchString) ||
                    m.Email.Contains(searchString) ||
                    m.Phone.Contains(searchString));
            }

            if (!string.IsNullOrEmpty(status))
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

            return await members.ToListAsync();
        }

        // GET: api/Members/5
        [HttpGet("{id}")]
        public async Task<ActionResult<Member>> GetMember(int id)
        {
            var member = await _context.Members
                .Include(m => m.Borrowings)
                .ThenInclude(m => m.Book)
                .FirstOrDefaultAsync(m => m.MemberID == id);

            if (member == null)
            {
                return NotFound();
            }

            return member;
        }

        // POST: api/Members
        [HttpPost]
        public async Task<ActionResult<Member>> PostMember(Member member)
        {
            try
            {
                // Check if email already exists
                var existingMember = await _context.Members
                    .FirstOrDefaultAsync(m => m.Email == member.Email);

                if (existingMember != null)
                {
                    return BadRequest(new { error = "Email already exists" });
                }

                member.JoinDate = DateTime.Now;
                _context.Members.Add(member);
                await _context.SaveChangesAsync();

                return CreatedAtAction(nameof(GetMember), new { id = member.MemberID }, member);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        // PUT: api/Members/5
        [HttpPut("{id}")]
        public async Task<IActionResult> PutMember(int id, Member member)
        {
            if (id != member.MemberID)
            {
                return BadRequest(new { error = "ID mismatch" });
            }

            try
            {
                // Check if email is taken by another member
                var existingMember = await _context.Members
                    .FirstOrDefaultAsync(m => m.Email == member.Email && m.MemberID != member.MemberID);

                if (existingMember != null)
                {
                    return BadRequest(new { error = "Email already exists" });
                }

                _context.Entry(member).State = EntityState.Modified;
                await _context.SaveChangesAsync();
                return Ok(member);
            }
            catch (Exception ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        // DELETE: api/Members/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteMember(int id)
        {
            var member = await _context.Members
                .Include(m => m.Borrowings)
                .FirstOrDefaultAsync(m => m.MemberID == id);

            if (member == null)
            {
                return NotFound();
            }

            if (member.Borrowings != null && member.Borrowings.Count > 0)
            {
                return BadRequest(new { error = "Cannot delete member with active borrowings" });
            }

            _context.Members.Remove(member);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        // GET: api/Members/Statistics
        [HttpGet("Statistics")]
        public async Task<ActionResult<object>> GetMemberStatistics()
        {
            var totalMembers = await _context.Members.CountAsync();
            var activeMembers = await _context.Borrowings
                .Where(b => b.Status == "Borrowed")
                .Select(b => b.MemberID)
                .Distinct()
                .CountAsync();

            var stats = new
            {
                TotalMembers = totalMembers,
                ActiveMembers = activeMembers,
                InactiveMembers = totalMembers - activeMembers,
                NewMembersThisMonth = await _context.Members
                    .CountAsync(m => m.JoinDate >= DateTime.Now.AddMonths(-1))
            };

            return stats;
        }
    }
}