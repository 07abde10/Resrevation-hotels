using System.Security.Claims;
using DarAtlas.Core.Data;
using DarAtlas.Core.Entities;
using DarAtlas.Core.Services;
using DarAtlas.Web.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Serilog;

namespace DarAtlas.Web.Controllers;

[Route("compte")]
public class AccountController : Controller
{
    private readonly AppDbContext _db;
    private readonly EmailService _mailer;

    public AccountController(AppDbContext db, EmailService mailer)
    {
        _db = db;
        _mailer = mailer;
    }

    [HttpGet("connexion")]
    public IActionResult Login(string? returnUrl) => View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost("connexion"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var email = vm.Email.Trim().ToLowerInvariant();
        var client = _db.Clients.FirstOrDefault(c => c.Email == email);
        if (client is null || !PasswordHasher.Verify(vm.Password, client.PasswordHash))
        {
            Log.Warning("Échec de connexion client pour {Email}", email);
            ModelState.AddModelError("", "Email ou mot de passe incorrect.");
            return View(vm);
        }

        await SignIn(client, vm.Remember);
        Log.Information("Connexion client {ClientId} ({Email})", client.Id, email);
        return LocalRedirectOrHome(vm.ReturnUrl);
    }

    [HttpGet("inscription")]
    public IActionResult Register(string? returnUrl) => View(new RegisterViewModel { ReturnUrl = returnUrl });

    [HttpPost("inscription"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var email = vm.Email.Trim().ToLowerInvariant();
        var client = _db.Clients.FirstOrDefault(c => c.Email == email);
        if (client is not null && client.HasWebAccount)
        {
            ModelState.AddModelError(nameof(vm.Email), "Un compte existe déjà avec cet email. Connectez-vous plutôt.");
            return View(vm);
        }

        if (client is null)
        {
            client = new Client { Email = email, CreatedAt = DateTime.Now };
            _db.Clients.Add(client);
        }
        // A guest already known at the desk keeps their history and simply gets a password.
        client.FirstName = vm.FirstName.Trim();
        client.LastName = vm.LastName.Trim();
        if (!string.IsNullOrWhiteSpace(vm.Phone)) client.Phone = vm.Phone.Trim();
        client.Country = string.IsNullOrWhiteSpace(vm.Country) ? "Maroc" : vm.Country.Trim();
        client.PasswordHash = PasswordHasher.Hash(vm.Password);
        _db.SaveChanges();

        Log.Information("Compte client créé : {ClientId} ({Email})", client.Id, email);
        await _mailer.SendAsync(Notifications.Welcome(client)); // envoi asynchrone

        await SignIn(client, true);
        return LocalRedirectOrHome(vm.ReturnUrl);
    }

    [HttpPost("deconnexion"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Redirect("/");
    }

    private async Task SignIn(Client client, bool persistent)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, client.Id.ToString()),
            new(ClaimTypes.Name, client.FirstName),
            new(ClaimTypes.Email, client.Email)
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = persistent });
    }

    private IActionResult LocalRedirectOrHome(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : Redirect("/reservations");
}
