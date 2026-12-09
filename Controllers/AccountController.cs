using Microsoft.AspNetCore.Mvc;
using PersonalManagement.Services;
using PersonalManagement.ViewModels;

namespace PersonalManagement.Controllers
{
    public class AccountController(IAccountService accountService) : Controller
    {
        [HttpGet]
        public IActionResult SignUp() => View(new SignUpViewModel());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SignUp(SignUpViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            if (!accountService.Create(model.Username, model.Password))
            {
                ModelState.AddModelError(nameof(model.Username), "That username is already taken.");
                return View(model);
            }

            TempData["AccountMessage"] = "Account created. Log in to continue.";
            return RedirectToAction(nameof(Login));
        }

        [HttpGet]
        public IActionResult Login() => View(new LoginViewModel());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var account = accountService.VerifyCredentials(model.Username, model.Password);
            if (account is null)
            {
                ModelState.AddModelError(string.Empty, "Invalid username or password.");
                return View(model);
            }

            HttpContext.Session.Clear();
            AccountSession.SetUserId(HttpContext.Session, account.Id);
            HttpContext.Session.SetString("AccountUsername", account.Username);
            return RedirectToAction("Index", "Schedule");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction(nameof(Login));
        }
    }
}
