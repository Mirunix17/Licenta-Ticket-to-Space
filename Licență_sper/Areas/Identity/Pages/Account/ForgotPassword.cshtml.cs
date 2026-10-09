using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Encodings.Web;
using Licență_sper.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;

namespace Licență_sper.Areas.Identity.Pages.Account
{
    /// <summary>
    /// Override al paginii default ForgotPassword din Microsoft.AspNetCore.Identity.UI.
    /// Diferența esențială: link-ul de reset include email-ul utilizatorului în query string,
    /// astfel încât pagina ResetPassword să-l poată pre-completa (read-only) — utilizatorul
    /// nu mai trebuie să tasteze manual adresa, iar UI-ul devine clar că reset-ul e legat
    /// strict de contul căruia i s-a trimis email-ul.
    /// </summary>
    public class ForgotPasswordModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IEmailSender _emailSender;

        public ForgotPasswordModel(UserManager<ApplicationUser> userManager, IEmailSender emailSender)
        {
            _userManager = userManager;
            _emailSender = emailSender;
        }

        [BindProperty]
        public InputModel Input { get; set; } = new();

        public class InputModel
        {
            [Required]
            [EmailAddress]
            public string Email { get; set; } = string.Empty;
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid) return Page();

            var user = await _userManager.FindByEmailAsync(Input.Email);
            // Nu confirmăm existența contului — întoarcem mereu către „check email" pentru
            // a nu permite enumerarea adreselor înregistrate.
            if (user == null || !await _userManager.IsEmailConfirmedAsync(user))
                return RedirectToPage("./ForgotPasswordConfirmation");

            var code = await _userManager.GeneratePasswordResetTokenAsync(user);
            code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
            var callbackUrl = Url.Page(
                "/Account/ResetPassword",
                pageHandler: null,
                values: new { area = "Identity", code, email = Input.Email },
                protocol: Request.Scheme);

            await _emailSender.SendEmailAsync(
                Input.Email,
                "Reset your Ticket to Space password",
                $"Please reset your password by <a href='{HtmlEncoder.Default.Encode(callbackUrl!)}'>clicking here</a>. " +
                "If you didn't request this, you can safely ignore this email.");

            return RedirectToPage("./ForgotPasswordConfirmation");
        }
    }
}
