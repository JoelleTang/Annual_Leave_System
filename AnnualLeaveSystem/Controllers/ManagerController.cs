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
    [Authorize(Roles = "Manager,Admin")]
    public class ManagerController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public ManagerController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: Manager/PendingRequests
        public async Task<IActionResult> PendingRequests(string searchString)
        {
            var pendingRequests = _context.LeaveRequests
                .Include(l => l.User)
                .Where(l => l.Status == "Pending");

            if (!string.IsNullOrEmpty(searchString))
            {
                pendingRequests = pendingRequests.Where(l =>
                    l.User.FullName.Contains(searchString) ||
                    l.User.Department.Contains(searchString));
            }

            ViewData["CurrentFilter"] = searchString;
            return View(await pendingRequests.OrderByDescending(l => l.SubmittedDate).ToListAsync());
        }

        // GET: Manager/Review/5
        public async Task<IActionResult> Review(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var leaveRequest = await _context.LeaveRequests
                .Include(l => l.User)
                .FirstOrDefaultAsync(m => m.LeaveRequestId == id);

            if (leaveRequest == null)
            {
                return NotFound();
            }

            return View(leaveRequest);
        }

        // POST: Manager/Approve/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id, string managerComments)
        {
            var leaveRequest = await _context.LeaveRequests
                .Include(l => l.User)
                .FirstOrDefaultAsync(l => l.LeaveRequestId == id);

            if (leaveRequest == null)
            {
                return NotFound();
            }

            if (leaveRequest.Status != "Pending")
            {
                TempData["Error"] = "This request has already been processed.";
                return RedirectToAction(nameof(PendingRequests));
            }

            var currentUser = await _userManager.GetUserAsync(User);
            
            // Deduct from user's leave balance
            var user = await _context.Users.FindAsync(leaveRequest.UserId);
            user.AnnualLeaveBalance -= leaveRequest.NumberOfDays;

            leaveRequest.Status = "Approved";
            leaveRequest.ProcessedDate = DateTime.Now;
            leaveRequest.ProcessedBy = currentUser.FullName;
            leaveRequest.ManagerComments = managerComments;

            _context.Update(leaveRequest);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Leave request approved successfully!";
            return RedirectToAction(nameof(PendingRequests));
        }

        // POST: Manager/Reject/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(int id, string managerComments)
        {
            var leaveRequest = await _context.LeaveRequests
                .Include(l => l.User)
                .FirstOrDefaultAsync(l => l.LeaveRequestId == id);

            if (leaveRequest == null)
            {
                return NotFound();
            }

            if (leaveRequest.Status != "Pending")
            {
                TempData["Error"] = "This request has already been processed.";
                return RedirectToAction(nameof(PendingRequests));
            }

            var currentUser = await _userManager.GetUserAsync(User);

            leaveRequest.Status = "Rejected";
            leaveRequest.ProcessedDate = DateTime.Now;
            leaveRequest.ProcessedBy = currentUser.FullName;
            leaveRequest.ManagerComments = managerComments;

            _context.Update(leaveRequest);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Leave request rejected.";
            return RedirectToAction(nameof(PendingRequests));
        }

        // GET: Manager/Dashboard
        public async Task<IActionResult> Dashboard()
        {
            var totalRequests = await _context.LeaveRequests.CountAsync();
            var pendingRequests = await _context.LeaveRequests.CountAsync(l => l.Status == "Pending");
            var approvedRequests = await _context.LeaveRequests.CountAsync(l => l.Status == "Approved");
            var rejectedRequests = await _context.LeaveRequests.CountAsync(l => l.Status == "Rejected");

            ViewBag.TotalRequests = totalRequests;
            ViewBag.PendingRequests = pendingRequests;
            ViewBag.ApprovedRequests = approvedRequests;
            ViewBag.RejectedRequests = rejectedRequests;

            // Recent requests
            var recentRequests = await _context.LeaveRequests
                .Include(l => l.User)
                .OrderByDescending(l => l.SubmittedDate)
                .Take(10)
                .ToListAsync();

            return View(recentRequests);
        }
    }
}
