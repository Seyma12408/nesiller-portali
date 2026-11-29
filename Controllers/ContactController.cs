using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Nesiller.Data;
using Nesiller.Models;

namespace Nesiller.Controllers;

[Route("iletisim")]
public class ContactController(PortalDb db, IConfiguration settings) : Controller
{
    [HttpGet("")]
    public IActionResult Index() => View(new ContactInput());

    [HttpPost(""), EnableRateLimiting("contact")]
    public async Task<IActionResult> Send(ContactInput form)
    {
        if (!ModelState.IsValid) return View("Index", form);
        db.ContactMessages.Add(new ContactMessage
        {
            Id = Guid.NewGuid(), Name = form.Name.Trim(), Email = form.Email.Trim(),
            Message = form.Message.Trim(), Received = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        TempData["Message"] = "Mesajınız alındı.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("gizlilik")]
    public IActionResult Privacy()
    {
        ViewBag.ContactEmail = settings["Portal:ContactEmail"];
        return View();
    }
}
