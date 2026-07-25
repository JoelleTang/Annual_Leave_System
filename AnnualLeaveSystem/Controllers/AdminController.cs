using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AnnualLeaveSystem.Data;
using AnnualLeaveSystem.Models;

namespace AnnualLeaveSystem.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public AdminController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: Admin/UserList
        public async Task<IActionResult> UserList(string searchString)
        {
            var users = _userManager.Users.AsQueryable();

            if (!string.IsNullOrEmpty(searchString))
            {
                users = users.Where(u =>
                    u.FullName.Contains(searchString) ||
                    u.Email.Contains(searchString) ||
                    u.Department.Contains(searchString));
            }

            ViewData["CurrentFilter"] = searchString;
            return View(await users.OrderBy(u => u.FullName).ToListAsync());
        }

        // GET: Admin/UserDetails/5
        public async Task<IActionResult> UserDetails(string id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            var roles = await _userManager.GetRolesAsync(user);
            ViewBag.Roles = string.Join(", ", roles);

            // Get user's leave requests
            var leaveRequests = await _context.LeaveRequests
                .Where(l => l.UserId == id)
                .OrderByDescending(l => l.SubmittedDate)
                .ToListAsync();

            ViewBag.LeaveRequests = leaveRequests;

            return View(user);
        }

        // GET: Admin/EditUser/5
        public async Task<IActionResult> EditUser(string id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            var roles = await _userManager.GetRolesAsync(user);
            ViewBag.CurrentRole = roles.FirstOrDefault();

            return View(user);
        }

        // POST: Admin/EditUser/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditUser(string id, ApplicationUser model, string role)
        {
            if (id != model.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    var user = await _userManager.FindByIdAsync(id);
                    user.FullName = model.FullName;
                    user.Department = model.Department;
                    user.AnnualLeaveBalance = model.AnnualLeaveBalance;

                    await _userManager.UpdateAsync(user);

                    // Update role if changed
                    var currentRoles = await _userManager.GetRolesAsync(user);
                    if (!currentRoles.Contains(role))
                    {
                        await _userManager.RemoveFromRolesAsync(user, currentRoles);
                        await _userManager.AddToRoleAsync(user, role);
                    }

                    TempData["Success"] = "User updated successfully!";
                    return RedirectToAction(nameof(UserList));
                }
                catch (Exception)
                {
                    TempData["Error"] = "An error occurred while updating the user.";
                }
            }
            return View(model);
        }

        // GET: Admin/DeleteUser/5
        public async Task<IActionResult> DeleteUser(string id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            var roles = await _userManager.GetRolesAsync(user);
            ViewBag.Roles = string.Join(", ", roles);

            return View(user);
        }

        // POST: Admin/DeleteUser/5
        [HttpPost, ActionName("DeleteUser")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteUserConfirmed(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            // Delete user's leave requests first
            var leaveRequests = _context.LeaveRequests.Where(l => l.UserId == id);
            _context.LeaveRequests.RemoveRange(leaveRequests);
            await _context.SaveChangesAsync();

            // Delete user
            await _userManager.DeleteAsync(user);

            TempData["Success"] = "User deleted successfully!";
            return RedirectToAction(nameof(UserList));
        }

        // GET: Admin/Dashboard
        public async Task<IActionResult> Dashboard()
        {
            ViewBag.TotalUsers = await _userManager.Users.CountAsync();
            ViewBag.TotalLeaveRequests = await _context.LeaveRequests.CountAsync();
            ViewBag.PendingRequests = await _context.LeaveRequests.CountAsync(l => l.Status == "Pending");
            ViewBag.ApprovedToday = await _context.LeaveRequests.CountAsync(l => 
                l.Status == "Approved" && l.ProcessedDate.HasValue && l.ProcessedDate.Value.Date == DateTime.Today);

            // Get statistics by department
            var departmentStats = await _userManager.Users
                .GroupBy(u => u.Department)
                .Select(g => new { Department = g.Key, Count = g.Count() })
                .ToListAsync();

            ViewBag.DepartmentStats = departmentStats;

            return View();
        }

        // GET: Admin/LeaveBalance
        public async Task<IActionResult> LeaveBalance()
        {
            var users = await _userManager.Users
                .OrderBy(u => u.AnnualLeaveBalance)
                .ToListAsync();

            return View(users);
        }

        // POST: Admin/ResetLeaveBalance
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetLeaveBalance(int defaultDays = 14)
        {
            var users = await _userManager.Users.ToListAsync();
            foreach (var user in users)
            {
                user.AnnualLeaveBalance = defaultDays;
                await _userManager.UpdateAsync(user);
            }

            TempData["Success"] = $"All users' leave balances have been reset to {defaultDays} days!";
            return RedirectToAction(nameof(LeaveBalance));
        }
    }
}
