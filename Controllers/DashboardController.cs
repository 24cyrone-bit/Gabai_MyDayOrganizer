using Microsoft.AspNetCore.Mvc;

namespace PersonalManagement.Controllers
{
    public class DashboardController : Controller
    {
        public IActionResult Index() => RedirectToAction("Index", "Schedule");
    }
}
