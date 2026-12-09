using BL;
using DAL;
using IBL;
using IDAL;
using MongoDB.Driver;
using BL.encryption;
using BL.NewFolder;
using BL.decryption;
using BL.RSAForMasterKay;
using IBL.RSAForMasterKey;
using MyProject.Common;
using MyProject.Common.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.IdentityModel.Tokens;
using System.Text;

namespace API
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            string connectionString = builder.Configuration["DB_setting:connectionString"];
            string dbName = builder.Configuration["DB_setting:dbName"];

            var jwtSecretKey = builder.Configuration["MySetting:JwtSecretKey"];
            var jwtIssuer = builder.Configuration["MySetting:JwtIssuer"];
            var jwtAudience = builder.Configuration["MySetting:JwtAudience"];
            var requireHttps = builder.Configuration.GetValue<bool>("MySetting:RequireHttps");
            var csrfTokenName = builder.Configuration["MySetting:CsrfTokenName"] ?? "X-CSRF-TOKEN";
            var csrfCookieName = builder.Configuration["MySetting:CsrfTokenCookieName"] ?? "__Secure-CsrfToken";

            var key = Encoding.UTF8.GetBytes(jwtSecretKey);

            // ----- האזנה ל-PORT שמספקת פלטפורמת הענן (Railway/Render) -----
            var port = Environment.GetEnvironmentVariable("PORT");
            if (!string.IsNullOrEmpty(port))
            {
                builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
            }

            builder.Services.AddAutoMapper(typeof(MappingProfile));

            builder.Logging.ClearProviders();
            builder.Logging.AddConsole();
            builder.Logging.AddDebug();

            builder.Services.AddScoped<IEncryptionProcess, EncryptionProcess>();
            builder.Services.AddScoped<IWebSitesBL, WebSitesBL>();
            builder.Services.AddScoped<IUsersBL, UsersBL>();
            builder.Services.AddScoped<IPasswordsBL, PasswordsBL>();

            // ----- נתיב מפתח RSA - כתיב וחוצה-פלטפורמות -----
            var rsaPrivateKeyPath = ResolveRsaPrivateKeyPath(builder.Configuration);
            builder.Services.AddSingleton<IRSAencryption>(provider => new RSAencryption(rsaPrivateKeyPath));

            builder.Services.AddScoped<IUsersRepository, UsersRepository>();
            builder.Services.AddScoped<IWebSitesRepository, WebSitesRepository>();
            builder.Services.AddScoped<IPasswordsRepository, PasswordsRepository>();
            builder.Services.AddScoped<IAuthenticationBL, AuthenticationBL>();
            builder.Services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
            builder.Services.AddScoped<IDecryptionProcess, DecryptionProcess>();
            builder.Services.AddScoped<IAESEncryptionBL, AESEncryptionBL>();

            builder.Services.AddSingleton<IMongoClient>(provider => new MongoClient(connectionString));
            builder.Services.AddSingleton(provider => provider.GetRequiredService<IMongoClient>().GetDatabase(dbName));
            builder.Services.AddSingleton<MongoDbService>(sp => new MongoDbService(connectionString, dbName));
            builder.Services.AddHttpClient();

            builder.Services.Configure<MySetting>(builder.Configuration.GetSection("MySetting"));
            builder.Services.AddAuthorization();
            builder.Services.AddControllers();
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen();

            // ----- CORS - origins מתוך קונפיגורציה/משתני סביבה -----
            // בפרודקשן: הגדר Cors__AllowedOrigins="https://your-app.vercel.app"
            var allowedOrigins = (builder.Configuration["Cors:AllowedOrigins"]
                    ?? "http://localhost:5173;https://localhost:5173")
                .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            builder.Services.AddCors(options =>
            {
                options.AddPolicy("AppCors", policy =>
                {
                    policy.WithOrigins(allowedOrigins)
                        .AllowAnyMethod()
                        .AllowAnyHeader()
                        .AllowCredentials()
                        .SetIsOriginAllowedToAllowWildcardSubdomains();
                });
            });

            builder.Services.AddSecureKeyManagement();

            builder.Services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.RequireHttpsMetadata = requireHttps;
                options.SaveToken = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(key),
                    ValidateIssuer = true,
                    ValidIssuer = jwtIssuer,
                    ValidateAudience = true,
                    ValidAudience = jwtAudience,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero
                };
            });

            builder.Services.AddAntiforgery(options =>
            {
                options.HeaderName = csrfTokenName;
                options.Cookie.Name = csrfCookieName;
                options.Cookie.HttpOnly = false;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.None;
            });

            // ----- כיבוד כותרות פרוקסי (TLS מסתיים אצל פרוקסי הענן) -----
            builder.Services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                options.KnownNetworks.Clear();
                options.KnownProxies.Clear();
            });

            var app = builder.Build();

            app.UseForwardedHeaders();

            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
                app.UseHttpsRedirection();
            }

            // ----- הגשת הלקוח (React build) מתוך wwwroot - פריסה מאוחדת -----
            app.UseDefaultFiles();
            app.UseStaticFiles();

            app.UseCors("AppCors");
            app.UseAuthentication();
            app.UseAuthorization();
            app.UseAntiforgery();
            app.MapControllers();

            // נתיבי SPA (react-router) שאינם API -> index.html
            if (File.Exists(Path.Combine(app.Environment.WebRootPath ?? "wwwroot", "index.html")))
            {
                app.MapFallbackToFile("index.html");
            }

            app.Run();
        }

        // נתיב קובץ מפתח RSA כתיב; אם סופק תוכן XML במשתנה סביבה - נכתב בהרצה ראשונה
        // כך המפתח יציב בין פריסות (cryptographySetting__PrivateKeyXml).
        private static string ResolveRsaPrivateKeyPath(IConfiguration configuration)
        {
            var configuredPath = configuration["cryptographySetting:PrivateKaeyPath"];

            // נתיב Windows מקודד-קשיח (C:\...) לא קיים על Linux - נשתמש בתיקייה כתיבה
            bool isWindowsPath = !string.IsNullOrEmpty(configuredPath)
                                 && configuredPath.Length > 1 && configuredPath[1] == ':';

            string path = (string.IsNullOrWhiteSpace(configuredPath) || isWindowsPath)
                ? Path.Combine(AppContext.BaseDirectory, "SecureKeys", "rsa.xml")
                : configuredPath;

            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            // seed מתוך משתנה סביבה לשמירת מפתח יציב בין פריסות
            var xmlFromEnv = configuration["cryptographySetting:PrivateKeyXml"];
            if (!string.IsNullOrWhiteSpace(xmlFromEnv) && !File.Exists(path))
            {
                File.WriteAllText(path, xmlFromEnv);
            }

            return path;
        }
    }
}
