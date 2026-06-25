using Microsoft.AspNetCore.Identity;

namespace LibraryManagementSystem.Models
{
    public class ApplicationUser : IdentityUser
    {
        // Add custom properties here
        public string? FullName { get; set; }
        public DateTime? CreatedAt { get; set; } = DateTime.Now;
        public bool IsActive { get; set; } = true;
    }
}