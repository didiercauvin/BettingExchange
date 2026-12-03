using BettingExchange.Api.Dal;
using BettingExchange.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// Aspire : télémétrie, health checks, service discovery
builder.AddServiceDefaults();

builder.Services.AddControllers();

// Classes concrètes, pas d'interfaces
builder.Services.AddScoped<UserDal>();
builder.Services.AddScoped<AccountDal>();
builder.Services.AddScoped<MarketDal>();
builder.Services.AddScoped<OrderDal>();
builder.Services.AddScoped<MatchDal>();
builder.Services.AddScoped<LedgerDal>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<CashOutService>();
builder.Services.AddScoped<MarketService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<SettlementService>();
builder.Services.AddScoped<AdminDal>();
builder.Services.AddScoped<ResetService>();

// Bots de liquidité (Bots:Enabled / Bots:IntervalMs dans appsettings.json)
builder.Services.AddSingleton(sp => new BotState { Enabled = builder.Configuration.GetValue("Bots:Enabled", true) });
builder.Services.AddHostedService<BotService>();

// Horloge des matchs : temps de jeu simulé, mi-temps, fin et règlement automatique (MatchClock:* dans appsettings.json)
builder.Services.AddSingleton(sp => new MatchClockState { Enabled = builder.Configuration.GetValue("MatchClock:Enabled", true) });
builder.Services.AddHostedService<MatchClockService>();

// Suspensions aléatoires des marchés (Suspensions:* dans appsettings.json)
builder.Services.AddSingleton(sp =>
{
    bool feature = builder.Configuration.GetValue("Suspensions:Enabled", false);
    return new SuspensionState { Available = feature, Enabled = feature };
});
builder.Services.AddHostedService<MarketSuspensionService>();

var app = builder.Build();

app.MapDefaultEndpoints();   // /health et /alive (développement)
app.MapControllers();

app.Run();
