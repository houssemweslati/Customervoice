using System.Threading.RateLimiting;
using Enquetes.Service.Crm;
using Enquetes.Service.Portail;
using Enquetes.Service.Taches;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
// Hébergement : IIS (module ASP.NET Core) sous Windows, ou systemd / Kestrel derrière un proxy sous Linux.
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 32 * 1024 * 1024);
Demarrage.Configurer(builder.Services, builder.Configuration);
var app = builder.Build();
Demarrage.Routes(app);
app.Run();

public static class Demarrage
{
    public static void Configurer(IServiceCollection s, IConfiguration cfg)
    {
        var crm = cfg.GetSection("Crm").Get<CrmOptions>() ?? new CrmOptions();
        s.AddSingleton(crm);
        s.AddHttpClient<WebApiClient>().ConfigurePrimaryHttpMessageHandler(() => WebApiClient.Gestionnaire(crm));
        s.AddTransient<IEnquetesStore, CrmStore>();
        s.AddSingleton<Func<DateTime>>(() => DateTime.UtcNow);
        s.AddSingleton(new FileAttente(cfg["Portail:DossierFile"] is { Length: > 0 } d ? d : Path.Combine(AppContext.BaseDirectory, "file-attente")));
        s.AddTransient<PortailService>();
        var fuseau = cfg["Portail:FuseauHoraire"] is { Length: > 0 } f ? TimeZoneInfo.FindSystemTimeZoneById(f) : TimeZoneInfo.Local;
        s.AddTransient(sp => new CampagneRunner(sp.GetRequiredService<IEnquetesStore>(), sp.GetRequiredService<Func<DateTime>>(), fuseau,
            sp.GetRequiredService<ILogger<CampagneRunner>>()));
        s.AddTransient<SuiviInvitations>();
        s.AddTransient<EscaladeRunner>();
        s.AddTransient<AnonymisationRunner>();
        if (!cfg.GetValue<bool>("Portail:TachesDesactivees")) s.AddHostedService<Planificateur>();

        var parMinute = cfg.GetValue("Portail:RequetesParMinute", 60);
        s.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy("ip", ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "?",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = parMinute, Window = TimeSpan.FromMinutes(1) }));
            o.AddPolicy("envoi", ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "?",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = Math.Max(5, parMinute / 6), Window = TimeSpan.FromMinutes(1) }));
        });
    }

    static string Langue(HttpRequest r) => r.Query["lang"].ToString() is "fr" or "ar" or "en" ? r.Query["lang"].ToString() : PortailService.Choisir(null, null, null, Navigateur(r));

    static IEnumerable<string> Navigateur(HttpRequest r) => r.Headers.AcceptLanguage.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(x => x.Split(';')[0]);

    static IResult Html(string html, int statut = 200) => Results.Content(html, "text/html; charset=utf-8", null, statut);

    static async Task<string> Corps(HttpRequest r) { using var lr = new StreamReader(r.Body); return await lr.ReadToEndAsync(); }

    static IResult Reponse(Envoi e, string langue) => e.Resultat switch
    {
        ResultatEnvoi.Enregistree or ResultatEnvoi.MiseEnFile or ResultatEnvoi.Robot => Results.Json(new { ok = true }),
        ResultatEnvoi.Invalide => Results.Json(new { ok = false, message = e.Message }, statusCode: 400),
        ResultatEnvoi.Expire => Results.Json(new { ok = false, page = "?etat=expire&lang=" + langue }, statusCode: 410),
        ResultatEnvoi.DejaRepondu => Results.Json(new { ok = false, page = "?etat=repondu&lang=" + langue }, statusCode: 409),
        _ => Results.Json(new { ok = false, page = "?etat=invalide&lang=" + langue }, statusCode: 404),
    };

    public static void Routes(WebApplication app)
    {
        app.UseExceptionHandler(e => e.Run(async ctx =>
        {
            ctx.Response.StatusCode = 503;
            ctx.Response.ContentType = "text/html; charset=utf-8";
            await ctx.Response.WriteAsync(Pages.Erreur(Langue(ctx.Request)));
        }));
        if (!app.Environment.IsDevelopment()) app.UseHsts();
        app.Use(async (ctx, next) =>
        {
            var h = ctx.Response.Headers;
            h["X-Content-Type-Options"] = "nosniff";
            h["X-Frame-Options"] = "DENY";
            h["Referrer-Policy"] = "no-referrer"; // le jeton est dans l'URL : ne jamais le transmettre à un autre site
            h["Content-Security-Policy"] = "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' https: data:; connect-src 'self'; frame-ancestors 'none'; form-action 'self'; base-uri 'none'";
            h["Cache-Control"] = ctx.Request.Path.StartsWithSegments("/static") ? "public, max-age=86400" : "no-store";
            await next();
        });
        app.UseStaticFiles();
        app.UseRateLimiter();

        app.MapGet("/sante", () => Results.Text("ok"));

        app.MapGet("/r/{jeton}", async (string jeton, HttpRequest r, PortailService p, CancellationToken ct) =>
        {
            var langue = Langue(r);
            switch (r.Query["etat"].ToString())
            {
                case "expire": return Html(Pages.Etat(EtatLien.Expire, langue));
                case "repondu": return Html(Pages.Etat(EtatLien.DejaRepondu, langue));
                case "invalide": return Html(Pages.Etat(EtatLien.Introuvable, langue));
            }
            var a = await p.Ouvrir(jeton, r.Query["lang"], Navigateur(r), ct);
            return a.Etat == EtatLien.Valide ? Html(Pages.Enquete(a)) : Html(Pages.Etat(a.Etat, a.Langue), a.Etat == EtatLien.Introuvable ? 404 : 410);
        }).RequireRateLimiting("ip");

        app.MapPost("/r/{jeton}", async (string jeton, HttpRequest r, PortailService p, CancellationToken ct) =>
            Reponse(await p.Repondre(jeton, await Corps(r), ct), Langue(r))).RequireRateLimiting("envoi");

        app.MapGet("/o/{fichier}", async (string fichier, PortailService p, CancellationToken ct) =>
        {
            if (fichier.EndsWith(".gif", StringComparison.OrdinalIgnoreCase)) await p.Pixel(fichier[..^4], ct);
            return Results.File(Pages.Pixel, "image/gif");
        }).RequireRateLimiting("ip");

        app.MapGet("/d/{jeton}", async (string jeton, HttpRequest r, PortailService p, CancellationToken ct) =>
            await p.LienDesinscriptionValide(jeton, ct) ? Html(Pages.Desinscription(Langue(r), jeton)) : Html(Pages.Etat(EtatLien.Introuvable, Langue(r)), 404))
            .RequireRateLimiting("ip");

        app.MapPost("/d/{jeton}", async (string jeton, HttpRequest r, PortailService p, CancellationToken ct) =>
        {
            var demande = r.HasFormContentType ? (await r.ReadFormAsync(ct))["lang"].ToString() : "";
            var langue = demande is "fr" or "ar" or "en" ? demande : Langue(r);
            return await p.Desinscrire(jeton, ct) ? Html(Pages.Desinscrit(langue)) : Html(Pages.Etat(EtatLien.Introuvable, langue), 404);
        }).RequireRateLimiting("envoi");

        app.MapGet("/q/{code}", async (string code, HttpRequest r, PortailService p, CancellationToken ct) =>
        {
            var a = await p.OuvrirPermanent(code, r.Query["lang"], Navigateur(r), ct);
            return a.Etat == EtatLien.Valide ? Html(Pages.Enquete(a)) : Html(Pages.Etat(EtatLien.Introuvable, a.Langue), 404);
        }).RequireRateLimiting("ip");

        app.MapPost("/q/{code}", async (string code, HttpRequest r, PortailService p, CancellationToken ct) =>
            Reponse(await p.RepondrePermanent(code, await Corps(r), ct), Langue(r))).RequireRateLimiting("envoi");
    }
}
