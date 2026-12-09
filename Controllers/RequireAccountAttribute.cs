using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using PersonalManagement.Services;

namespace PersonalManagement.Controllers;

[AttributeUsage(AttributeTargets.Class)]
public sealed class RequireAccountAttribute : Attribute, IAuthorizationFilter
{
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (AccountSession.TryGetUserId(context.HttpContext.Session, out _))
            return;

        context.Result = HttpMethods.IsGet(context.HttpContext.Request.Method)
            ? new RedirectToActionResult("Login", "Account", null)
            : new UnauthorizedResult();
    }
}
