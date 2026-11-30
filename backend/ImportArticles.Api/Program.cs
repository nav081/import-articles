using System.IdentityModel.Tokens.Jwt;
using System.Text;
using ImportArticles.Api.Data;
using ImportArticles.Api.Domain;
using ImportArticles.Api.Options;
using ImportArticles.Api.Payments;
using ImportArticles.Api.Security;
using ImportArticles.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

builder.Services.Configure<MongoOptions>(config.GetSection("Mongo"));
builder.Services.Configure<JwtOptions>(config.GetSection("Jwt"));
builder.Services.Configure<FrontendOptions>(config.GetSection("Frontend"));
builder.Services.Configure<SeedOptions>(config.GetSection("Seed"));
builder.Services.Configure<CompanyOptions>(config.GetSection("Company"));

var jwt = config.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (jwt.Key.Length < 32)
    throw new InvalidOperationException("Jwt:Key must be set and at least 32 characters long.");

builder.Services.AddSingleton(new ImportArticles.Api.Security.SecretProtector(config["Encryption:Key"] ?? ""));

builder.Services.AddSingleton<AppDb>();
builder.Services.AddSingleton<DbInitializer>();
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<AccessService>();
builder.Services.AddSingleton<PaymentSettingsService>();
builder.Services.AddSingleton<EmailSettingsService>();
builder.Services.AddSingleton<AuditService>();
builder.Services.AddSingleton<ImageStorage>();
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
builder.Services.AddSingleton<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
builder.Services.AddMemoryCache();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = JwtRegisteredClaimNames.Name,
        };
    });

builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddSingleton<IAuthorizationHandler, PermissionHandler>();
builder.Services.AddAuthorization();

builder.Services.AddHttpClient<RazorpayGateway>();
builder.Services.AddHttpClient<PayPalGateway>();
builder.Services.AddSingleton<StripeGateway>();
builder.Services.AddSingleton<IPaymentGateway>(sp => sp.GetRequiredService<StripeGateway>());
builder.Services.AddSingleton<IPaymentGateway>(sp => sp.GetRequiredService<RazorpayGateway>());
builder.Services.AddSingleton<IPaymentGateway>(sp => sp.GetRequiredService<PayPalGateway>());

var frontendUrl = config.GetSection("Frontend").Get<FrontendOptions>()?.BaseUrl ?? "http://localhost:4200";
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(frontendUrl.TrimEnd('/')).AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

await app.Services.GetRequiredService<DbInitializer>().InitializeAsync();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
var uploadsRoot = app.Services.GetRequiredService<ImageStorage>().RootPath;
Directory.CreateDirectory(uploadsRoot);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsRoot),
    RequestPath = ImageStorage.RequestPath,
});
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program;
