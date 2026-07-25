using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using AnnualLeaveSystem.Models;
using AnnualLeaveSystem.Data;

namespace AnnualLeaveSystem.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public HomeController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            if (User.Identity.IsAuthenticated)
            {
                var currentUser = await _userManager.GetUserAsync(User);

                ViewBag.TotalUsers = _context.Users.Count();
                ViewBag.PendingRequests = _context.LeaveRequests.Count(l => l.Status == "Pending");
                ViewBag.ApprovedRequests = _context.LeaveRequests.Count(l => l.Status == "Approved");
                ViewBag.LeaveBalance = currentUser.AnnualLeaveBalance;
                ViewBag.UserFullName = currentUser.FullName;
            }

            return View();
        }

        public IActionResult About()
        {
            ViewData["Message"] = "Annual Leave Management System";
            return View();
        }

        public IActionResult Contact()
        {
            ViewData["Message"] = "Contact Us";
            return View();
        }

        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }

    public class ErrorViewModel
    {
        public string RequestId { get; set; }
        public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
    }
}