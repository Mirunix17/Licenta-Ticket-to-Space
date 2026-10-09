using Licență_sper.Data;
using Licență_sper.Services;
using Licență_sper.Hubs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
{
    options.SignIn.RequireConfirmedAccount = true;

    // Setări parolă
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 6;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = false;

    // Un singur cont per adresă de email. Identity default mapează UserName=Email,
    // dar constraint-ul UNIQUE pe Email face explicit ce era implicit prin UserName
    // — și împiedică orice variant de scaffolding să creeze conturi duplicate.
    options.User.RequireUniqueEmail = true;
})
.AddEntityFrameworkStores<ApplicationDbContext>();

// SignalR folosește negocierea HTTP; redirect 302 la Login rupe clientul JS — returnăm 401 pentru hub.
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Events.OnRedirectToLogin = context =>
    {
        if (context.Request.Path.StartsWithSegments("/gameHub"))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }
        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
});

builder.Services.AddSignalR()
    .AddJsonProtocol(options =>
    {
        options.PayloadSerializerOptions.PropertyNamingPolicy =
            System.Text.Json.JsonNamingPolicy.CamelCase;
    });
builder.Services.AddSingleton<GameService>();
builder.Services.AddSingleton<AiPlayerService>();

// Email Sender
builder.Services.AddTransient<IEmailSender, EmailSender>();

builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Middleware specific pentru eșecuri la trimiterea email-urilor (înregistrare, reset parolă,
// confirmare email). Fără asta, paginile Identity propagă excepția → utilizatorul vede un
// 500 Internal Server Error generic. Cu middleware-ul, trimitem un mesaj clar și un link înapoi.
app.Use(async (ctx, next) =>
{
    try { await next(); }
    catch (Licență_sper.Services.EmailSendException ex)
    {
        var log = ctx.RequestServices.GetRequiredService<ILogger<Program>>();
        log.LogWarning(ex, "EmailSendException caught by middleware on {Path}", ctx.Request.Path);
        if (!ctx.Response.HasStarted)
        {
            ctx.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            ctx.Response.ContentType = "text/html; charset=utf-8";
            await ctx.Response.WriteAsync(
                "<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>Email service unavailable</title>" +
                "<style>body{font-family:system-ui,sans-serif;background:#05071a;color:#dde;display:flex;align-items:center;justify-content:center;min-height:100vh;margin:0}" +
                ".box{max-width:520px;padding:32px;background:rgba(255,255,255,0.04);border:1px solid rgba(63,224,255,0.2);border-radius:12px;text-align:center}" +
                "h1{color:#3fe0ff;margin-top:0}a{color:#3fe0ff}</style></head><body><div class=\"box\">" +
                "<h1>Email service unavailable</h1>" +
                "<p>We could not send the confirmation email at this time. Your account may have been created — please try logging in or contact support.</p>" +
                "<p><a href=\"/\">Back to home</a></p></div></body></html>");
        }
    }
});

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapRazorPages();

app.MapHub<GameHub>("/gameHub");

app.Run();