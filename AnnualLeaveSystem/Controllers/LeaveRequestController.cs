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
    [Authorize]
    public class LeaveRequestController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public LeaveRequestController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: LeaveRequest
        public async Task<IActionResult> Index(string searchString, string sortOrder, string statusFilter)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            var isAdmin = User.IsInRole("Admin");
            var isManager = User.IsInRole("Manager");

            // Start with base query
            IQueryable<LeaveRequest> leaveRequests = _context.LeaveRequests.Include(l => l.User);

            // Filter by user role
            if (!isAdmin && !isManager)
            {
                // Regular users only see their own requests
                leaveRequests = leaveRequests.Where(l => l.UserId == currentUser.Id);
            }
            // Managers and Admins see all requests

            // Search filter
            if (!string.IsNullOrEmpty(searchString))
            {
                leaveRequests = leaveRequests.Where(l => 
                    l.User.FullName.Contains(searchString) ||
                    l.LeaveType.Contains(searchString) ||
                    l.Reason.Contains(searchString));
            }

            // Status filter
            if (!string.IsNullOrEmpty(statusFilter))
            {
                leaveRequests = leaveRequests.Where(l => l.Status == statusFilter);
            }

            // Sorting
            ViewData["DateSortParm"] = sortOrder == "Date" ? "date_desc" : "Date";
            ViewData["StatusSortParm"] = sortOrder == "Status" ? "status_desc" : "Status";
            ViewData["CurrentFilter"] = searchString;
            ViewData["StatusFilter"] = statusFilter;

            switch (sortOrder)
            {
                case "date_desc":
                    leaveRequests = leaveRequests.OrderByDescending(l => l.SubmittedDate);
                    break;
                case "Date":
                    leaveRequests = leaveRequests.OrderBy(l => l.SubmittedDate);
                    break;
                case "status_desc":
                    leaveRequests = leaveRequests.OrderByDescending(l => l.Status);
                    break;
                case "Status":
                    leaveRequests = leaveRequests.OrderBy(l => l.Status);
                    break;
                default:
                    leaveRequests = leaveRequests.OrderByDescending(l => l.SubmittedDate);
                    break;
            }

            return View(await leaveRequests.ToListAsync());
        }

        // GET: LeaveRequest/Details/5
        public async Task<IActionResult> Details(int? id)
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

            // Check permission
            var currentUser = await _userManager.GetUserAsync(User);
            if (!User.IsInRole("Admin") && !User.IsInRole("Manager") && leaveRequest.UserId != currentUser.Id)
            {
                return Forbid();
            }

            return View(leaveRequest);
        }

        // GET: LeaveRequest/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: LeaveRequest/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(LeaveRequest leaveRequest)
        {
            System.Diagnostics.Debug.WriteLine("=== CREATE METHOD CALLED ===");
            System.Diagnostics.Debug.WriteLine($"ModelState.IsValid: {ModelState.IsValid}");

            if (!ModelState.IsValid)
            {
                System.Diagnostics.Debug.WriteLine("ModelState is INVALID");
                foreach (var error in ModelState.Values.SelectMany(v => v.Errors))
                {
                    System.Diagnostics.Debug.WriteLine($"Error: {error.ErrorMessage}");
                }
                return View(leaveRequest);
            }

            var currentUser = await _userManager.GetUserAsync(User);
            System.Diagnostics.Debug.WriteLine($"Current User: {currentUser?.FullName ?? "NULL"}");

            // Calculate number of days
            leaveRequest.NumberOfDays = CalculateBusinessDays(leaveRequest.StartDate, leaveRequest.EndDate);
            System.Diagnostics.Debug.WriteLine($"Number of Days: {leaveRequest.NumberOfDays}");

            // Validate leave balance
            if (currentUser.AnnualLeaveBalance < leaveRequest.NumberOfDays)
            {
                System.Diagnostics.Debug.WriteLine($"INSUFFICIENT BALANCE: Has {currentUser.AnnualLeaveBalance}, needs {leaveRequest.NumberOfDays}");
                ModelState.AddModelError("", "Insufficient leave balance. You have " + currentUser.AnnualLeaveBalance + " days remaining.");
                return View(leaveRequest);
            }

            // Validate dates
            if (leaveRequest.EndDate < leaveRequest.StartDate)
            {
                System.Diagnostics.Debug.WriteLine("END DATE BEFORE START DATE");
                ModelState.AddModelError("EndDate", "End date cannot be earlier than start date.");
                return View(leaveRequest);
            }

            leaveRequest.UserId = currentUser.Id;
            leaveRequest.Status = "Pending";
            leaveRequest.SubmittedDate = DateTime.Now;

            System.Diagnostics.Debug.WriteLine($"About to save: User={currentUser.FullName}, Type={leaveRequest.LeaveType}, Days={leaveRequest.NumberOfDays}");

            try
            {
                _context.Add(leaveRequest);
                await _context.SaveChangesAsync();

                System.Diagnostics.Debug.WriteLine("✓ SAVE SUCCESSFUL!");
                System.Diagnostics.Debug.WriteLine($"LeaveRequestId: {leaveRequest.LeaveRequestId}");

                TempData["Success"] = "Leave request submitted successfully!";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"✗ SAVE FAILED: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"Stack Trace: {ex.StackTrace}");
                ModelState.AddModelError("", "Error saving request: " + ex.Message);
                return View(leaveRequest);
            }
        }

        // GET: LeaveRequest/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var leaveRequest = await _context.LeaveRequests.FindAsync(id);
            if (leaveRequest == null)
            {
                return NotFound();
            }

            // Check permission
            var currentUser = await _userManager.GetUserAsync(User);
            if (!User.IsInRole("Admin") && leaveRequest.UserId != currentUser.Id)
            {
                return Forbid();
            }

            // Only allow edit if status is Pending
            if (leaveRequest.Status != "Pending")
            {
                TempData["Error"] = "Cannot edit a request that has been processed.";
                return RedirectToAction(nameof(Index));
            }

            return View(leaveRequest);
        }

        // POST: LeaveRequest/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, LeaveRequest leaveRequest)
        {
            if (id != leaveRequest.LeaveRequestId)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    var existingRequest = await _context.LeaveRequests.FindAsync(id);
                    var currentUser = await _userManager.GetUserAsync(User);

                    // Check permission
                    if (!User.IsInRole("Admin") && existingRequest.UserId != currentUser.Id)
                    {
                        return Forbid();
                    }

                    // Validate dates
                    if (leaveRequest.EndDate < leaveRequest.StartDate)
                    {
                        ModelState.AddModelError("EndDate", "End date cannot be earlier than start date.");
                        return View(leaveRequest);
                    }

                    // Update fields
                    existingRequest.LeaveType = leaveRequest.LeaveType;
                    existingRequest.StartDate = leaveRequest.StartDate;
                    existingRequest.EndDate = leaveRequest.EndDate;
                    existingRequest.Reason = leaveRequest.Reason;
                    existingRequest.NumberOfDays = CalculateBusinessDays(leaveRequest.StartDate, leaveRequest.EndDate);

                    _context.Update(existingRequest);
                    await _context.SaveChangesAsync();
                    
                    TempData["Success"] = "Leave request updated successfully!";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!LeaveRequestExists(leaveRequest.LeaveRequestId))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
                return RedirectToAction(nameof(Index));
            }
            return View(leaveRequest);
        }

        // POST: LeaveRequest/Withdraw/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Withdraw(int id)
        {
            var leaveRequest = await _context.LeaveRequests.FindAsync(id);
            if (leaveRequest == null)
            {
                return NotFound();
            }

            var currentUser = await _userManager.GetUserAsync(User);
            if (!User.IsInRole("Admin") && leaveRequest.UserId != currentUser.Id)
            {
                return Forbid();
            }

            if (leaveRequest.Status == "Pending" || leaveRequest.Status == "Approved")
            {
                // If approved, return the days to balance
                if (leaveRequest.Status == "Approved")
                {
                    var user = await _context.Users.FindAsync(leaveRequest.UserId);
                    user.AnnualLeaveBalance += leaveRequest.NumberOfDays;
                }

                leaveRequest.Status = "Withdrawn";
                leaveRequest.ProcessedDate = DateTime.Now;
                _context.Update(leaveRequest);
                await _context.SaveChangesAsync();
                
                TempData["Success"] = "Leave request withdrawn successfully!";
            }
            else
            {
                TempData["Error"] = "Cannot withdraw this request.";
            }

            return RedirectToAction(nameof(Index));
        }

        // GET: LeaveRequest/Delete/5
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int? id)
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

        // POST: LeaveRequest/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var leaveRequest = await _context.LeaveRequests.FindAsync(id);
            _context.LeaveRequests.Remove(leaveRequest);
            await _context.SaveChangesAsync();
            
            TempData["Success"] = "Leave request deleted successfully!";
            return RedirectToAction(nameof(Index));
        }

        // Helper method to calculate business days
        private int CalculateBusinessDays(DateTime startDate, DateTime endDate)
        {
            int businessDays = 0;
            DateTime current = startDate;

            while (current <= endDate)
            {
                if (current.DayOfWeek != DayOfWeek.Saturday && current.DayOfWeek != DayOfWeek.Sunday)
                {
                    businessDays++;
                }
                current = current.AddDays(1);
            }

            return businessDays;
        }

        private bool LeaveRequestExists(int id)
        {
            return _context.LeaveRequests.Any(e => e.LeaveRequestId == id);
        }
    }
}
