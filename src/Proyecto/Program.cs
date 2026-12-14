using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Proyecto.Models.Domain;
using Proyecto.Repositories.Abstract;
using Proyecto.Repositories.Implementation;
using Proyecto.Security;
using Proyecto.Services;

var builder = WebApplication.CreateBuilder(args);

// MVC + protección CSRF en todos los formularios POST
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});
builder.Services.AddHttpContextAccessor();

// --- Capa de servicios / repositorios ---
builder.Services.AddScoped<IUserAuthService, UserAuthService>();
builder.Services.AddScoped<IProveedorService, ProveedorService>();
builder.Services.AddScoped<IClienteService, ClienteService>();
builder.Services.AddScoped<IPedidoService, PedidoService>();
builder.Services.AddScoped<IInventarioService, InventarioService>();
builder.Services.AddScoped<IAuditoriaService, AuditoriaService>();
builder.Services.AddScoped<IReporteService, ReporteService>();
builder.Services.AddScoped<IResguardoService, ResguardoService>();
builder.Services.AddScoped<IPermisoService, PermisoService>();
builder.Services.AddScoped<ICorreoService, CorreoService>();

// --- Auditoría automática (interceptor de EF Core) ---
builder.Services.AddScoped<AuditoriaInterceptor>();

builder.Services.AddDbContext<DBContext>((sp, opt) =>
{
    if (builder.Environment.IsDevelopment())
    {
        // Muestra el SQL generado en la consola (sólo en desarrollo)
        opt.LogTo(Console.WriteLine, new[] { DbLoggerCategory.Database.Command.Name }, LogLevel.Information)
           .EnableSensitiveDataLogging();
    }

    opt.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"));
    opt.AddInterceptors(sp.GetRequiredService<AuditoriaInterceptor>());
});

// --- Identity: usuarios + grupos (roles) ---
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddEntityFrameworkStores<DBContext>()
    .AddDefaultTokenProviders()
    .AddErrorDescriber<Proyecto.Security.IdentityErrorDescriberEs>();

// Si a un usuario le cambian los grupos o lo deshabilitan, su sesión se revalida en 1 minuto.
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/UserAuth/Login";
    options.LogoutPath = "/UserAuth/Logout";
    options.AccessDeniedPath = "/UserAuth/AccesoDenegado";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

// --- Autorización por permisos (patentes asignadas a grupos) ---
builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermisoPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermisoHandler>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
else
{
    app.UseDeveloperExceptionPage();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// --- Migraciones + datos iniciales ---
using (var ambiente = app.Services.CreateScope())
{
    var services = ambiente.ServiceProvider;
    try
    {
        var context = services.GetRequiredService<DBContext>();
        var usuarioManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var permisos = services.GetRequiredService<IPermisoService>();

        if (context.Database.IsSqlServer())
            await context.Database.MigrateAsync();      // aplica las migraciones pendientes
        else
            await context.Database.EnsureCreatedAsync(); // otros motores (ej. pruebas de integración)

        await LoadDataBase.CargarDatos(context, usuarioManager, roleManager, permisos,
                                       services.GetRequiredService<IInventarioService>());
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Ocurrió un error cargando la base de datos.");
    }
}

app.Run();

// Necesario para las pruebas de integración (WebApplicationFactory<Program>)
public partial class Program { }
