using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

using StarterProject.Data;
using Microsoft.AspNetCore.ResponseCompression;
using System.IO.Compression;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using StarterProject.Middleware;
using System.Text;
using StarterProject.Dependencies;

//using StaticSiteGenerator;

var builder = WebApplication.CreateBuilder(args);

// إعدادات الترميز للغة العربية
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.DefaultRequestCulture = new Microsoft.AspNetCore.Localization.RequestCulture("ar-SA");
    options.SupportedCultures = new List<System.Globalization.CultureInfo> { new System.Globalization.CultureInfo("ar-SA") };
    options.SupportedUICultures = new List<System.Globalization.CultureInfo> { new System.Globalization.CultureInfo("ar-SA") };
});

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

// Enable detailed error pages in development
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddDatabaseDeveloperPageExceptionFilter();
}

builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
{
    // تسهيل تسجيل الدخول للتطوير
    options.SignIn.RequireConfirmedAccount = false;
    options.SignIn.RequireConfirmedEmail = false;
    options.SignIn.RequireConfirmedPhoneNumber = false;

    // إعدادات كلمة المرور
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Password.RequiredLength = 6;

    // إعدادات القفل
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;

    // إعدادات المستخدم - السماح بتسجيل الدخول باسم المستخدم
    options.User.RequireUniqueEmail = false;
    options.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+";
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

// إضافة إعدادات تسجيل الدخول باسم المستخدم
builder.Services.Configure<IdentityOptions>(options =>
{
    options.User.RequireUniqueEmail = false;
});

// Configure cookie settings to use custom login page
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Auth/Login";
    options.LogoutPath = "/Auth/Logout";
    options.AccessDeniedPath = "/Auth/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromDays(30);
    options.SlidingExpiration = true;
});
builder.Services.AddControllersWithViews(options =>
{
    // إعدادات ترميز صحيحة للغة العربية
    options.ModelBindingMessageProvider.SetValueMustNotBeNullAccessor(_ => "هذا الحقل مطلوب");
});

// Add Image Upload Service
builder.Services.AddScoped<StarterProject.Services.IImageUploadService, StarterProject.Services.ImageUploadService>();

// Add Response Compression - تعديل لإصلاح تعارض Browser Link
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
    options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(new[]
    {
        "text/css",
        "text/javascript",
        "text/plain",
        "text/xml",
        "text/json",
        "application/javascript",
        "application/json",
        "application/xml",
        "image/svg+xml",
        "image/x-icon",
        "font/woff",
        "font/woff2",
        "font/ttf",
        "font/otf",
        "font/eot",
        "application/ld+json",
        "application/manifest+json"
    });

    // استثناء HTML في بيئة التطوير لتجنب تعارض Browser Link
    if (builder.Environment.IsDevelopment())
    {
        // لا نضغط HTML في بيئة التطوير
    }
    else
    {
        options.MimeTypes = options.MimeTypes.Concat(new[] { "text/html" });
    }
});

// Configure Compression Levels
builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Optimal;
});

builder.Services.Configure<GzipCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Optimal;
});

// Add Response Caching
builder.Services.AddResponseCaching(options =>
{
    options.MaximumBodySize = 64 * 1024 * 1024; // 64MB
    options.SizeLimit = 100 * 1024 * 1024; // 100MB
});

// Add Memory Cache
builder.Services.AddMemoryCache();

// Add Distributed Cache (Redis or SQL Server)
builder.Services.AddDistributedMemoryCache();

// Configure Static File Options with Enhanced Caching
builder.Services.Configure<StaticFileOptions>(options =>
{
    options.OnPrepareResponse = ctx =>
    {
        var headers = ctx.Context.Response.Headers;
        var contentType = ctx.Context.Response.ContentType;
        var path = ctx.Context.Request.Path.Value?.ToLowerInvariant();
        var env = ctx.Context.RequestServices.GetRequiredService<IWebHostEnvironment>();

        // Enhanced caching strategy
        if (contentType != null)
        {
            // في بيئة التطوير، نعطل التخزين المؤقت للملفات المدعومة من LiveReload
            if (env.IsDevelopment())
            {
                if (contentType.Contains("css") || contentType.Contains("javascript") || contentType.Contains("html"))
                {
                    headers.Append("Cache-Control", "no-cache, no-store, must-revalidate");
                    headers.Append("Pragma", "no-cache");
                    headers.Append("Expires", "0");
                }
                else if (contentType.Contains("image"))
                {
                    headers.Append("Cache-Control", "public, max-age=3600"); // 1 hour for images in dev
                }
                else if (contentType.Contains("font"))
                {
                    headers.Append("Cache-Control", "public, max-age=3600"); // 1 hour for fonts in dev
                }
                else
                {
                    headers.Append("Cache-Control", "public, max-age=3600"); // 1 hour default in dev
                }
            }
            else
            {
                // Images: 1 year with immutable
                if (contentType.Contains("image"))
                {
                    headers.Append("Cache-Control", "public, max-age=31536000, immutable");
                }
                // Fonts: 1 year with immutable
                else if (contentType.Contains("font"))
                {
                    headers.Append("Cache-Control", "public, max-age=31536000, immutable");
                }
                // CSS/JS with version: 1 year
                else if (path != null && (path.Contains("?v=") || path.Contains(".min.") || path.Contains("bundle")))
                {
                    headers.Append("Cache-Control", "public, max-age=31536000, immutable");
                }
                // Other CSS/JS: 1 week
                else if (contentType.Contains("css") || contentType.Contains("javascript"))
                {
                    headers.Append("Cache-Control", "public, max-age=604800");
                }
                // HTML: 1 hour
                else if (contentType.Contains("html"))
                {
                    headers.Append("Cache-Control", "public, max-age=3600");
                }
            }
        }

        // Security headers for static files - فقط في الإنتاج
        if (!env.IsDevelopment())
        {
            headers.Append("X-Content-Type-Options", "nosniff");
            headers.Append("X-Frame-Options", "SAMEORIGIN");
            headers.Append("X-XSS-Protection", "1; mode=block");
        }

        // Enable compression for static files - فقط في الإنتاج
        if (!string.IsNullOrEmpty(path) && !env.IsDevelopment())
        {
            var extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension == ".js" || extension == ".css" || extension == ".json" ||
                extension == ".svg" || extension == ".xml" || extension == ".txt")
            {
                headers.Append("Content-Encoding", "gzip");
            }
        }
    };
});

//Initialize the LiveReload server
builder.Services.AddLiveReloadSupport();

var app = builder.Build();

// Add custom error handling middleware
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Exception)
    {
        if (app.Environment.IsDevelopment())
        {
            throw; // Let the developer exception page handle it
        }
        else
        {
            context.Response.StatusCode = 500;
            await context.Response.WriteAsync("حدث خطأ في النظام. يرجى المحاولة مرة أخرى لاحقاً.");
        }
    }
});

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment() || app.Environment.IsProduction())
{
    app.UseMigrationsEndPoint();
    app.UseDeveloperExceptionPage();
    app.UseStatusCodePages();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseStatusCodePagesWithReExecute("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

// Use Response Compression (before Static Files) - مع إعداد شرطي للتطوير
if (!app.Environment.IsDevelopment())
{
    app.UseResponseCompression();
}
else
{
    // في بيئة التطوير، نستخدم Response Compression ولكن نعطلها للملفات المدعومة من LiveReload
    app.UseResponseCompression();
}

// Use Response Caching - فقط في الإنتاج
if (!app.Environment.IsDevelopment())
{
    app.UseResponseCaching();
}

// Add Security Headers with Enhanced CSP - فقط في الإنتاج
if (!app.Environment.IsDevelopment())
{
    app.Use(async (context, next) =>
    {
        // Enhanced Content Security Policy
        var csp = "default-src 'self'; " +
                  "script-src 'self' 'unsafe-inline' 'unsafe-eval' https://cdn.jsdelivr.net https://unpkg.com https://www.googletagmanager.com https://www.google-analytics.com https://ssl.google-analytics.com https://www.googletagmanager.com https://tagmanager.google.com https://analytics.ahrefs.com; " +
                  "script-src-elem 'self' 'unsafe-inline' https://cdn.jsdelivr.net https://unpkg.com https://www.googletagmanager.com https://www.google-analytics.com https://ssl.google-analytics.com https://tagmanager.google.com https://analytics.ahrefs.com; " +
                  "style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net https://unpkg.com https://fonts.googleapis.com; " +
                  "style-src-elem 'self' 'unsafe-inline' https://cdn.jsdelivr.net https://unpkg.com https://fonts.googleapis.com; " +
                  "font-src 'self' data: https://fonts.gstatic.com https://cdn.jsdelivr.net https://unpkg.com; " +
                  "img-src 'self' data: https: http: blob:; " +
                  "connect-src 'self' http://localhost:* https://localhost:* ws://localhost:* wss://localhost:* ws://127.0.0.1:* wss://127.0.0.1:* ws://* wss://* https://www.google-analytics.com https://analytics.google.com https://ssl.google-analytics.com https://*.google-analytics.com https://www.googletagmanager.com https://tagmanager.google.com https://www.google.com https://analytics.ahrefs.com; " +
                  "frame-src 'self' https://www.google.com https://www.googletagmanager.com; " +
                  "object-src 'none'; " +
                  "base-uri 'self'; " +
                  "form-action 'self'; " +
                  "upgrade-insecure-requests;";

        context.Response.Headers.Append("Content-Security-Policy", csp);
        context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
        context.Response.Headers.Append("X-Frame-Options", "SAMEORIGIN");
        context.Response.Headers.Append("X-XSS-Protection", "1; mode=block");
        context.Response.Headers.Append("Referrer-Policy", "strict-origin-when-cross-origin");
        context.Response.Headers.Append("Permissions-Policy", "geolocation=(), microphone=(), camera=(), payment=()");
        context.Response.Headers.Append("X-Download-Options", "noopen");
        context.Response.Headers.Append("X-Permitted-Cross-Domain-Policies", "none");
        context.Response.Headers.Append("Strict-Transport-Security", "max-age=31536000; includeSubDomains; preload");

        await next();
    });
}

// HTTPS Redirection - إجباري لجميع الطلبات
app.UseHttpsRedirection();

//Live Reload - يجب أن يكون قبل UseStaticFiles
app.UseLiveReloadIfDev(app.Environment);

// Use Static Files with caching headers
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        // Different cache durations for different file types
        var headers = ctx.Context.Response.Headers;
        var contentType = ctx.Context.Response.ContentType;

        if (contentType != null)
        {
            // في بيئة التطوير، نعطل التخزين المؤقت للملفات المدعومة من LiveReload
            if (app.Environment.IsDevelopment())
            {
                if (contentType.Contains("css") || contentType.Contains("javascript") || contentType.Contains("html"))
                {
                    headers.Append("Cache-Control", "no-cache, no-store, must-revalidate");
                    headers.Append("Pragma", "no-cache");
                    headers.Append("Expires", "0");
                }
                else if (contentType.Contains("image"))
                {
                    headers.Append("Cache-Control", "public, max-age=3600"); // 1 hour for images in dev
                }
                else
                {
                    headers.Append("Cache-Control", "public, max-age=3600"); // 1 hour default in dev
                }
            }
            else
            {
                // Images: 1 year
                if (contentType.Contains("image"))
                {
                    headers.Append("Cache-Control", "public, max-age=31536000, immutable");
                }
                // CSS/JS with version: 1 year
                else if (ctx.Context.Request.Path.Value.Contains("?v=") ||
                         ctx.Context.Request.Path.Value.Contains(".min."))
                {
                    headers.Append("Cache-Control", "public, max-age=31536000, immutable");
                }
                // Other CSS/JS: 1 week
                else if (contentType.Contains("css") || contentType.Contains("javascript"))
                {
                    headers.Append("Cache-Control", "public, max-age=604800");
                }
                // HTML: no cache
                else if (contentType.Contains("html"))
                {
                    headers.Append("Cache-Control", "no-cache, no-store, must-revalidate");
                    headers.Append("Pragma", "no-cache");
                    headers.Append("Expires", "0");
                }
                // Default: 1 day
                else
                {
                    headers.Append("Cache-Control", "public, max-age=86400");
                }
            }
        }
    }
});

// إعدادات الترميز للغة العربية
app.UseRequestLocalization();

// معالجة النص العربي
app.UseArabicTextProcessing();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// إعدادات تسجيل الدخول والخروج
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/Admin") && !(context.User.Identity?.IsAuthenticated ?? false))
    {
        context.Response.Redirect("/Auth/Login?returnUrl=" + Uri.EscapeDataString(context.Request.Path + context.Request.QueryString));
        return;
    }

    // Redirect admin users away from public site (except when viewing site intentionally)
    if (context.User.Identity?.IsAuthenticated == true &&
        context.User.IsInRole("Admin") &&
        !context.Request.Path.StartsWithSegments("/Admin") &&
        !context.Request.Path.StartsWithSegments("/Auth") &&
        !context.Request.Query.ContainsKey("fromAdmin"))
    {
        var path = context.Request.Path.Value?.ToLower();
        var publicPaths = new[] { "/", "/home", "/product", "/articles", "/pricing", "/offers" };

        if (publicPaths.Any(p => path == p || path?.StartsWith(p + "/") == true))
        {
            context.Response.Redirect("/Admin");
            return;
        }
    }
    await next();
});

// Product routes - يجب أن تكون قبل Legacy routes
app.MapControllerRoute(
    name: "product",
    pattern: "Product/{productUrl}",
    defaults: new { controller = "Product", action = "Index" });

app.MapControllerRoute(
    name: "wood-alternative",
    pattern: "Product/wood-alternative",
    defaults: new { controller = "Product", action = "Product", productUrl = "wood-alternative" });

// Articles routes - مسار واحد فقط لتجنب التكرار
app.MapControllerRoute(
    name: "articles",
    pattern: "articles",
    defaults: new { controller = "Home", action = "Articles" });

app.MapControllerRoute(
    name: "articles-filtered",
    pattern: "articles/{productType}",
    defaults: new { controller = "Home", action = "Articles" });

// Redirect Home/Articles to articles to avoid duplicate content
app.MapControllerRoute(
    name: "home-articles-redirect",
    pattern: "Home/Articles",
    defaults: new { controller = "Home", action = "RedirectToArticles" });

app.MapControllerRoute(
    name: "home-articles-filtered-redirect",
    pattern: "Home/Articles/{productType}",
    defaults: new { controller = "Home", action = "RedirectToArticles" });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// Catch-all route for 404 errors
app.MapFallback(async context =>
{
    context.Response.StatusCode = 404;
    context.Response.Redirect("/Home/PageNotFound");
});

// Debug route to test if routing is working!
app.MapGet("/test", () => "Routing is working!");
app.MapGet("/test-articles", () => "Articles route is accessible!");

// Explicit robots.txt route
app.MapGet("/robots.txt", () => {
    var robotsContent = @"# Robots.txt for mmlakataltatawor.com
# Last updated: 2025-01-15

User-agent: *
Allow: /

# Allow all main pages
Allow: /Product/
Allow: /Home/
Allow: /articles
Allow: /contact
Allow: /about

# Allow product categories
Allow: /Product/sandwich-panel
Allow: /Product/hangars
Allow: /Product/shades

# Disallow admin and private areas
Disallow: /admin/
Disallow: /private/
Disallow: /temp/
Disallow: /logs/
Disallow: /bin/
Disallow: /obj/
Disallow: /Dependencies/
Disallow: /Tools/

# Disallow search and filter pages to avoid duplicate content
Disallow: /search
Disallow: /filter
Disallow: /*?*
Disallow: /*&*

# Allow important files and assets
Allow: /sitemap.xml
Allow: /robots.txt
Allow: /css/
Allow: /js/
Allow: /assets/
Allow: /Libs/
Allow: /img/

# Specific rules for different bots
User-agent: Googlebot
Allow: /
Crawl-delay: 1

User-agent: Bingbot
Allow: /
Crawl-delay: 1

User-agent: Slurp
Allow: /
Crawl-delay: 2

# Block bad bots
User-agent: AhrefsBot
Disallow: /

User-agent: SemrushBot
Disallow: /

User-agent: MJ12bot
Disallow: /

# Sitemap index
Sitemap: https://mmlakataltatawor.com/sitemap-index.xml

# Host directive for canonical domain
Host: https://mmlakataltatawor.com";

    return Results.Text(robotsContent, "text/plain");
});

// Explicit sitemap routes
app.MapGet("/sitemap.xml", () => {
    var sitemapPath = Path.Combine(app.Environment.WebRootPath, "sitemap.xml");
    if (File.Exists(sitemapPath))
    {
        var content = File.ReadAllText(sitemapPath);
        return Results.Text(content, "application/xml");
    }
    return Results.NotFound("Sitemap not found");
});

app.MapGet("/sitemap-index.xml", () => {
    var sitemapPath = Path.Combine(app.Environment.WebRootPath, "sitemap-index.xml");
    if (File.Exists(sitemapPath))
    {
        var content = File.ReadAllText(sitemapPath);
        return Results.Text(content, "application/xml");
    }
    return Results.NotFound("Sitemap index not found");
});

app.MapGet("/sitemap-products.xml", () => {
    var sitemapPath = Path.Combine(app.Environment.WebRootPath, "sitemap-products.xml");
    if (File.Exists(sitemapPath))
    {
        var content = File.ReadAllText(sitemapPath);
        return Results.Text(content, "application/xml");
    }
    return Results.NotFound("Products sitemap not found");
});

app.MapGet("/sitemap-articles.xml", () => {
    var sitemapPath = Path.Combine(app.Environment.WebRootPath, "sitemap-articles.xml");
    if (File.Exists(sitemapPath))
    {
        var content = File.ReadAllText(sitemapPath);
        return Results.Text(content, "application/xml");
    }
    return Results.NotFound("Articles sitemap not found");
});

app.MapGet("/sitemap-categories.xml", () => {
    var sitemapPath = Path.Combine(app.Environment.WebRootPath, "sitemap-categories.xml");
    if (File.Exists(sitemapPath))
    {
        var content = File.ReadAllText(sitemapPath);
        return Results.Text(content, "application/xml");
    }
    return Results.NotFound("Categories sitemap not found");
});

// app.MapRazorPages(); // Disabled - using custom Auth controller

// Seed database with initial data
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
    // Apply migrations to create database and tables
    try
    {
        await context.Database.MigrateAsync();
    }
    catch (Exception ex)
    {
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Error applying database migrations");
    }

    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

    try
    {
        await DataSeeder.SeedData(context, userManager, roleManager);
    }
    catch (Exception ex)
    {
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "An error occurred while seeding the database.");
    }
}

//Static Site Generator
// app.UseStaticGeneration(@"F:\Output\Directory");
// 🚀 توليد ملف Sitemap
// app.UseSitemapGenerator();

app.Run();
