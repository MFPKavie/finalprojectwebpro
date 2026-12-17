using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using PassItOn.Data;
using PassItOn.Util;

var builder = WebApplication.CreateBuilder(args);

// ---- services ---------------------------------------------------------------------------
// the connection string comes from appsettings.json (or ConnectionStrings__PassItOn on a host);
// the password only ever comes from the PIO_DB_PASSWORD environment variable, never a file
builder.Services.AddSingleton(new Db(
    builder.Configuration.GetConnectionString("PassItOn")
        ?? throw new InvalidOperationException("ConnectionStrings:PassItOn is not set"),
    Environment.GetEnvironmentVariable("PIO_DB_PASSWORD")));
builder.Services.AddSingleton<UserDao>();
builder.Services.AddSingleton<CategoryDao>();
builder.Services.AddSingleton<ListingDao>();
builder.Services.AddSingleton<PhotoDao>();
builder.Services.AddSingleton<OfferDao>();
builder.Services.AddSingleton<ReviewDao>();
builder.Services.AddSingleton<ReportDao>();
builder.Services.AddSingleton<WishlistDao>();
builder.Services.AddSingleton<Uploads>();

// The keys that sign the login cookie and the anti-forgery tokens. Shared hosting such as MonsterASP.NET
// gives each site a "private" folder next to wwwroot; keeping the keys there means a restart doesn't
// log everyone out or break open forms. On your own computer the default storage stays.
string keysParent = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", "private"));
if (Directory.Exists(keysParent))
{
    builder.Services.AddDataProtection()
        .SetApplicationName("PassItOn")
        .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(keysParent, "keys")));
}

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/login";
        options.ReturnUrlParameter = "next";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        options.SlidingExpiration = true;
        options.Events.OnRedirectToLogin = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized; // fetch() reads this, not a login page
            }
            else if (HttpMethods.IsGet(context.Request.Method))
            {
                context.Response.Redirect(context.RedirectUri);
            }
            else
            {
                context.Response.Redirect("/login"); // a POST can't be replayed after logging in
            }
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden; // shown by the /error page
            return Task.CompletedTask;
        };
    });
builder.Services.AddAuthorization(options =>
    options.AddPolicy("Admin", policy => policy.RequireRole("admin")));

builder.Services.AddRazorPages(options =>
{
    // a login is needed everywhere except the pages anyone may read
    options.Conventions.AuthorizeFolder("/");
    options.Conventions.AuthorizeFolder("/Admin", "Admin");
    options.Conventions.AllowAnonymousToPage("/Index");
    options.Conventions.AllowAnonymousToPage("/Listings/Detail");
    options.Conventions.AllowAnonymousToPage("/Seller");
    options.Conventions.AllowAnonymousToPage("/Login");
    options.Conventions.AllowAnonymousToPage("/Register");
    options.Conventions.AllowAnonymousToPage("/Error");
    options.Conventions.AddPageRoute("/Index", ""); // the home page; /listings is the search page
});

// ---- the pipeline -------------------------------------------------------------------------
var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error"); // one sentence, no stack trace
}
app.UseStatusCodePagesWithReExecute("/error/{0}"); // 403, 404 and 400 get the site's own page
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication(); // who is this? (reads the cookie)
app.UseAuthorization();  // may they see this page?

// the image bytes live in MySQL, so a free host that wipes its disk loses nothing
app.MapGet("/photo/{name}", async (string name, PhotoDao photos, HttpContext http) =>
{
    if (!Uploads.IsOurName(name)) return Results.NotFound();
    byte[]? data = await photos.ReadFileAsync(name);
    if (data == null) return Results.NotFound();
    http.Response.Headers["X-Content-Type-Options"] = "nosniff";
    http.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
    return Results.File(data, Uploads.ContentType(name));
});

// Ajax (Lecture 9): the heart button toggles a listing in the wishlist and gets JSON back
app.MapPost("/api/wishlist", async (HttpContext http, IAntiforgery antiforgery,
                                    ListingDao listings, WishlistDao wishlist) =>
{
    http.Response.Headers.CacheControl = "no-store";
    try
    {
        await antiforgery.ValidateRequestAsync(http); // the token travels in the RequestVerificationToken header
    }
    catch (AntiforgeryValidationException)
    {
        return Results.Json(new { error = "csrf" }, statusCode: StatusCodes.Status403Forbidden);
    }
    var form = await http.Request.ReadFormAsync();
    int? listingId = Validate.IntBetween(form["listingId"], 1, int.MaxValue);
    var listing = listingId == null ? null : await listings.FindByIdAsync(listingId.Value);
    if (listing == null)
    {
        return Results.Json(new { error = "No such listing." }, statusCode: StatusCodes.Status404NotFound);
    }
    int me = http.User.Id();
    if (listing.SellerId == me)
    {
        return Results.Json(new { error = "You can't save your own listing." }, statusCode: StatusCodes.Status400BadRequest);
    }
    bool saved = await wishlist.ToggleAsync(me, listing.Id);
    return Results.Json(new { saved, count = await wishlist.CountAsync(listing.Id) });
}).RequireAuthorization();

app.MapRazorPages();

app.Run();
