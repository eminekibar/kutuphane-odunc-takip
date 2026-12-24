using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using KutuphaneOdunc.Components;
using KutuphaneOdunc.Components.Account;
using KutuphaneOdunc.Data;
using KutuphaneOdunc.Models;
using KutuphaneOdunc.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Oturum ve kimlik (Identity). Giriş, kayıt ve hesap sayfaları Components/Account altında.
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<IdentityUserAccessor>();
builder.Services.AddScoped<IdentityRedirectManager>();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();

builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = IdentityConstants.ApplicationScheme;
        options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
    })
    .AddIdentityCookies();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("'DefaultConnection' bağlantı dizesi bulunamadı.");
// Blazor Server'da bir kullanıcı bağlantısı (circuit) uzun yaşar ve DbContext aynı anda iki işlemde
// kullanılamaz. Bu yüzden servisler her işlem için factory'den kısa ömürlü bir context açar.
// AddDbContextFactory, Identity'nin kullandığı scoped ApplicationDbContext kaydını da yapar.
builder.Services.AddDbContextFactory<ApplicationDbContext>(options => options.UseSqlite(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

// E-posta gönderen bir servis olmadığı için hesap onayı istenmiyor; kayıt olan kullanıcı hemen giriş yapar.
builder.Services.AddIdentityCore<ApplicationUser>(options => options.SignIn.RequireConfirmedAccount = false)
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders()
    .AddClaimsPrincipalFactory<AppClaimsPrincipalFactory>()
    .AddErrorDescriber<TurkishIdentityErrorDescriber>();

builder.Services.AddSingleton<IEmailSender<ApplicationUser>, IdentityNoOpEmailSender>();

// Uygulama servisleri. Blazor Server'da scoped servis, her kullanıcı bağlantısı (circuit) için bir tane oluşur.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<ICatalogService, CatalogService>();
builder.Services.AddScoped<ICatalogAdminService, CatalogAdminService>();
builder.Services.AddScoped<ILoanService, LoanService>();
builder.Services.AddScoped<IBookService>(sp => new BookService(sp.GetRequiredService<IWebHostEnvironment>().ContentRootFileProvider));
builder.Services.AddScoped<ILocalStorageService, LocalStorageService>();
builder.Services.AddScoped<LibraryState>();
builder.Services.AddScoped<ProfileService>();
builder.Services.AddScoped<ToastService>();

var app = builder.Build();

// Veritabanı yoksa oluşturulur, eksik migration'lar uygulanır, ardından örnek veri
// (roller, deneme hesapları, kitaplar, ödünç kayıtları) eklenir. Ayrıca bir kurulum adımı gerekmez.
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await db.Database.MigrateAsync();
    await SeedData.InitializeAsync(scope.ServiceProvider);
}

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

// Bilinmeyen bir adres doğrudan açılınca boş bir 404 yerine "Sayfa bulunamadı" sayfası gösterilir.
app.UseStatusCodePagesWithReExecute("/not-found");
app.UseHttpsRedirection();

app.UseStaticFiles();
app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

// Identity'nin /Account sayfalarının ihtiyaç duyduğu ek adresler (çıkış, harici giriş vb.).
app.MapAdditionalIdentityEndpoints();

app.Run();
