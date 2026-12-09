using Microsoft.AspNetCore.Mvc;

namespace PersonalManagement.Controllers
{
    public class HomeController : Controller
    {
        public IActionResult Index() => View();
    }
}
