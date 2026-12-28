using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using CodeBuildDeploy.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CodeBuildDeploy.Pages.Home;

public class ContactModel(ContactEmailSender emailSender) : PageModel
{
    [ViewData]
    public string Title { get; } = "Contact";

    [ViewData]
    public string Message { get; } = "Get in touch...";

    [BindProperty]
    public EnquiryInput Input { get; set; } = new();

    [TempData]
    public bool EnquirySent { get; set; }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
            return Page();

        var sent = await emailSender.SendAsync(Input.Name.Trim(), Input.Email.Trim(), Input.Message.Trim(),
            HttpContext.RequestAborted);
        if (!sent)
        {
            ModelState.AddModelError(string.Empty, "Your enquiry could not be sent. Please try again or email us directly.");
            return Page();
        }

        EnquirySent = true;
        return RedirectToPage();
    }

    public sealed class EnquiryInput
    {
        [Required, StringLength(120)]
        [Display(Name = "Your name")]
        public string Name { get; set; } = string.Empty;

        [Required, EmailAddress, StringLength(254)]
        [Display(Name = "Your email")]
        public string Email { get; set; } = string.Empty;

        [Required, StringLength(4000)]
        [Display(Name = "Your message")]
        public string Message { get; set; } = string.Empty;
    }
}
