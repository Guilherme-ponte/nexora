using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Nexora.Api.Middleware;
using Nexora.Application;
using Nexora.Application.Abstractions;
using Nexora.Infrastructure;
using Nexora.Infrastructure.Data;
using Nexora.Infrastructure.Security;

var builder = WebApplication.CreateBuilder(args);

// ---------- Camadas ----------
builder.Services.AddAplicacao();
builder.Services.AddInfraestrutura(builder.Configuration);

// ---------- Controllers e JSON ----------
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull);
builder.Services.AddProblemDetails();

// ---------- Autenticação JWT ----------
var jwt = builder.Configuration.GetSection(JwtOptions.Secao).Get<JwtOptions>() ?? new JwtOptions();
if (jwt.Chave.Length < 32)
    throw new InvalidOperationException("Configure Jwt:Chave com pelo menos 32 caracteres (variável de ambiente Jwt__Chave).");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Emissor,
            ValidateAudience = true,
            ValidAudience = jwt.Audiencia,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Chave)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
        // Revogação: um token válido de conta bloqueada ou excluída deixa de funcionar
        // na requisição seguinte, sem esperar as 8 horas de validade.
        o.Events = new JwtBearerEvents
        {
            OnTokenValidated = async contexto =>
            {
                var valor = contexto.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value
                            ?? contexto.Principal?.FindFirst("sub")?.Value;
                var usuarios = contexto.HttpContext.RequestServices.GetRequiredService<IUsuarioRepository>();
                if (!int.TryParse(valor, out var id) || !await usuarios.EstaAtivoAsync(id, contexto.HttpContext.RequestAborted))
                    contexto.Fail("Conta bloqueada ou removida.");
            }
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy("Aluno", p => p.RequireRole("Aluno"))
    .AddPolicy("Professor", p => p.RequireRole("Professor", "Administrador"))
    .AddPolicy("Administrador", p => p.RequireRole("Administrador"));

// ---------- CORS: site (GitHub Pages / Azure) e desenvolvimento local ----------
var origens = builder.Configuration.GetSection("Cors:Origens").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(o => o.AddPolicy("site", p => p
    .WithOrigins(origens)
    .AllowAnyHeader()
    .AllowAnyMethod()));

// ---------- Limite de tentativas no login (força bruta) ----------
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("login", contexto => RateLimitPartition.GetFixedWindowLimiter(
        contexto.Connection.RemoteIpAddress?.ToString() ?? "anonimo",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});

// ---------- Monitoramento ----------
builder.Services.AddHealthChecks().AddDbContextCheck<NexoraDbContext>("sqlserver");

// ---------- Documentação (Swagger / OpenAPI) ----------
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Nexora Learning API",
        Version = "v1",
        Description = "API REST da Nexora Learning: autenticação, cursos, matrículas, progresso, painéis e sincronização."
    });
    var esquema = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Cole o token recebido em /api/auth/login.",
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
    };
    c.AddSecurityDefinition("Bearer", esquema);
    c.AddSecurityRequirement(new OpenApiSecurityRequirement { { esquema, Array.Empty<string>() } });
    var xml = Path.Combine(AppContext.BaseDirectory, "Nexora.Api.xml");
    if (File.Exists(xml)) c.IncludeXmlComments(xml);
});

var app = builder.Build();

// ---------- Pipeline ----------
app.UseMiddleware<ErroGlobalMiddleware>();

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Habilitado"))
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.DocumentTitle = "Nexora API");
}

if (!app.Environment.IsDevelopment())
    app.UseHsts();

app.Use(async (contexto, proximo) =>
{
    // Cabeçalhos básicos de segurança
    contexto.Response.Headers["X-Content-Type-Options"] = "nosniff";
    contexto.Response.Headers["X-Frame-Options"] = "DENY";
    contexto.Response.Headers["Referrer-Policy"] = "no-referrer";
    await proximo();
});

app.UseCors("site");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");
app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();

app.Run();

/// <summary>Exposto para testes de integração (WebApplicationFactory).</summary>
public partial class Program { }
